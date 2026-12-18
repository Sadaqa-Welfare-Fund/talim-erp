using System.Net.Sockets;
using Azure.Provisioning.PostgreSql;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

// Reads a non-secret parameter with an optional default. Use only for non-sensitive values.
static string GetParameter(IConfigurationSection section, string key, string defaultValue = "")
    => section[key] ?? defaultValue;

// Reads a secret value. In Development, falls back to a dev-only default if missing so the
// template runs out-of-the-box. In any other environment, missing secrets throw — the AppHost
// refuses to launch with placeholder credentials in production.
string GetSecret(string key, string developmentDefault)
{
    var value = builder.Configuration[$"Parameters:{key}"];
    if (!string.IsNullOrEmpty(value))
    {
        return value;
    }

    if (builder.Environment.IsDevelopment())
    {
        return developmentDefault;
    }

    throw new InvalidOperationException(
        $"Required secret 'Parameters:{key}' is not configured. Set it via dotnet user-secrets, " +
        $"environment variable Parameters__{key.Replace('-', '_')}, or --parameter {key}=...");
}

var parameters = builder.Configuration.GetSection("Parameters");

// Define parameters for PostgreSQL — password is secret-flagged so the dashboard masks it.
var postgresUser = builder.AddParameter("postgres-user");
var postgresPassword = builder.AddParameter("postgres-password", secret: true);

var postgresUserValue = GetParameter(parameters, "postgres-user", "postgres");
var postgresPasswordValue = GetSecret("postgres-password", developmentDefault: "pass!");

var keycloakRealmValue = GetParameter(parameters, "keycloak-realm", "talim.erp");

#region Local Email Container
// Papercut SMTP container for email testing. Declared outside the if so the gateway wiring below can
// reference its endpoint when it exists; null outside Development (prod email goes Resend/SendGrid).
IResourceBuilder<ContainerResource>? papercut = null;
if (builder.Environment.IsDevelopment())
{
  papercut = builder.AddContainer("papercut", "jijiechen/papercut", "latest")
  .WithEndpoint("smtp", e =>
  {
    // Container port only — the host port is the orchestrator's to assign. Pinning it to 25 was the
    // defect: the DCP proxy cannot bind 127.0.0.1:25 unelevated on macOS, fails silently, and every
    // dev email dialed a dead port. See change fix-dev-smtp-endpoint-wiring.
    e.TargetPort = 25;
    e.Protocol = ProtocolType.Tcp;
    e.UriScheme = "smtp";
  })
  .WithEndpoint("ui", e =>
  {
    e.TargetPort = 37408;
    e.Port = 37408;
    e.UriScheme = "http";
  });
}

#endregion

#region Storage
var storage = builder.AddAzureStorage("Storage");
if (builder.Environment.IsDevelopment())
{
  // Fixed ports + a data volume so locally-stored blob URLs (http://127.0.0.1:27000/...)
  // keep resolving across restarts during development.
  //
  // --skipApiVersionCheck is required, not tuning. Azure.Storage.Blobs negotiates a service API version newer
  // than any released Azurite recognises (12.29.1 sends 2026-06-06; 3.36.0 is the newest published emulator),
  // and Azurite rejects the request outright with InvalidHeaderValue rather than degrading — so every blob call
  // fails locally without it. The flag is Azurite's own documented escape hatch, named in the error it raises,
  // and relaxes only the version handshake. Development-only: it lives inside RunAsEmulator, so real Azure
  // Storage is never affected.
  storage.RunAsEmulator(azurite => azurite
    .WithBlobPort(27000)
    .WithQueuePort(27001)
    .WithTablePort(27002)
    .WithDataVolume()
    .WithArgs("--skipApiVersionCheck"));
}
var blobs = storage.AddBlobs("BlobConnection");
#endregion


#region Database Server Setup
var postgres = builder.AddAzurePostgresFlexibleServer("postgres")
  .WithPasswordAuthentication(userName: postgresUser, password: postgresPassword)
  .ConfigureInfrastructure(infra =>
  {
    var flexibleServer = infra.GetProvisionableResources()
                              .OfType<PostgreSqlFlexibleServer>()
                              .Single();

    flexibleServer.Sku = new PostgreSqlFlexibleServerSku
    {
      Tier = PostgreSqlFlexibleServerSkuTier.Burstable,
      Name = "Standard_B2s" // 2 vCPUs, 4 GB RAM, good balance for small apps
    };

    flexibleServer.Tags.Add("Project", "Talim.Erp");
    flexibleServer.Tags.Add("Environment", "Production");
  }).RunAsContainer(container => container.WithPgAdmin().WithPgWeb().WithDataVolume());

#endregion

#region Database Creation
var notificationsDatabase = postgres.AddDatabase("notificationsdb");
var identityDatabase = postgres.AddDatabase("identitydb");
var srmDatabase = postgres.AddDatabase("srmdb");
// messagingdb is the Wolverine MAIN store for shared infrastructure only (inbox, durable local queues,
// scheduled, dead-letter). Each module's transactional outbox envelopes live co-located in the module's
// own database (identitydb/notificationsdb), not here.
var messagingDatabase = postgres.AddDatabase("messagingdb");
#endregion

#region Redis Cache
var redis = builder.AddContainer("redis", "redis", "latest")
    .WithEndpoint("tcp", e =>
    {
      e.TargetPort = 6379;
      e.Port = 6379;
      e.Protocol = ProtocolType.Tcp;
      e.UriScheme = "redis";
    });
var redisEndpoint = redis.GetEndpoint("tcp");
#endregion

#region Keycloak Identity Provider (external)
// Keycloak is hosted externally (https://auth.sadaqa.org.au); the AppHost no longer runs a local
// container. The gateway validates access tokens against this realm and the Identity module calls its
// Admin REST API. Override any value via AppHost configuration / user-secrets / environment variables.
var keycloakRealm = keycloakRealmValue;
var keycloakBaseUrl = (builder.Configuration["Keycloak:BaseUrl"] ?? "https://auth.sadaqa.org.au").TrimEnd('/');
// One client for dev and prod (erp-portal): the gateway audience-validates its tokens and the same
// client's service account backs the Identity module's Admin API access.
var erpClientId = builder.Configuration["Keycloak:Portals:Erp:ClientId"] ?? "erp-portal";
#endregion

#region API Gateway
var apiGateway = builder.AddProject<Projects.Talim_Erp_ApiGateway>("apigateway")
    .WithReference(notificationsDatabase)
    .WithReference(identityDatabase)
    .WithReference(srmDatabase)
    .WithReference(messagingDatabase)
    .WithEnvironment("ConnectionStrings__redis", redisEndpoint)
    .WithEnvironment("Cors__WebOrigin", builder.Configuration["Cors:WebOrigin"] ?? "http://localhost:3000")
    .WithEnvironment("Cors__MobileOrigin", builder.Configuration["Cors:MobileOrigin"] ?? "https://localhost:7002")
    .WithEnvironment("Keycloak__BaseUrl", keycloakBaseUrl)
    .WithEnvironment("Keycloak__Realm", keycloakRealm)
    .WithEnvironment("Keycloak__Portals__Erp__ClientId", erpClientId)
    .WithEnvironment("Keycloak__Portals__MainWebsite__ClientId", builder.Configuration["Keycloak:Portals:MainWebsite:ClientId"] ?? "")
    // Identity module Admin API access via client-credentials on the same erp-portal client (its service
    // account holds realm-management view-users/query-users/view-realm). The secret is NOT set here — supply
    // Identity:Keycloak:ClientSecret via AppHost user-secrets / environment so it never lands in source.
    .WithEnvironment("Identity__Keycloak__BaseUrl", keycloakBaseUrl)
    .WithEnvironment("Identity__Keycloak__Realm", keycloakRealm)
    .WithEnvironment("Identity__Keycloak__UserLookupTemplate", builder.Configuration["Identity:Keycloak:UserLookupTemplate"] ?? "/admin/realms/{realm}/users/{0}")
    .WithEnvironment("Identity__Keycloak__AllowUntrustedCertificates", builder.Configuration["Identity:Keycloak:AllowUntrustedCertificates"] ?? "false")
    .WithEnvironment("Identity__Keycloak__ClientId", builder.Configuration["Identity:Keycloak:ClientId"] ?? erpClientId)
    .WithEnvironment("Identity__Keycloak__ClientSecret", builder.Configuration["Identity:Keycloak:ClientSecret"] ?? "")
    .WithEnvironment("Authorization__BootstrapAdminRole", builder.Configuration["Authorization:BootstrapAdminRole"] ?? "platform-admin")
    // ADR-0009 C3 seed admin. SeedAdminSubject is the reliable path (a Keycloak sub, no admin API needed);
    // set it via AppHost config / user-secrets. SeedAdminEmails can be added in the gateway appsettings.
    .WithEnvironment("Access__SeedAdminSubject", builder.Configuration["Access:SeedAdminSubject"] ?? "")
    // Off unless a config source says otherwise. Provisioning a user WITH a password creates a sign-in path that
    // bypasses federated identity, so the absent-means-false default is the posture wanted everywhere except a
    // developer machine (see appsettings.Development.json).
    .WithEnvironment("Identity__Provisioning__AllowTemporaryPassword", builder.Configuration["Identity:Provisioning:AllowTemporaryPassword"] ?? "false")
    .WithReference(blobs)
    .WaitFor(postgres);

if (papercut is not null)
{
    // Endpoint reference, never a literal: the SMTP host/port follow whatever the orchestrator assigned to
    // the Papercut proxy. A literal here is the defect this replaced (drift + unbindable 127.0.0.1:25).
    var papercutSmtp = papercut.GetEndpoint("smtp");
    apiGateway
        .WithEnvironment(context =>
        {
            context.EnvironmentVariables["Notifications__Smtp__Host"] = papercutSmtp.Property(EndpointProperty.Host);
            context.EnvironmentVariables["Notifications__Smtp__Port"] = papercutSmtp.Property(EndpointProperty.Port);
        })
        .WaitFor(papercut);
}
#endregion


builder.Build().Run();
