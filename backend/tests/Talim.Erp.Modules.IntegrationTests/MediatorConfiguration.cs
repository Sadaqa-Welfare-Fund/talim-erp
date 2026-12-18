using Mediator;
using Microsoft.Extensions.DependencyInjection;

// This test project hosts its own aggregated Mediator, generated over the single module assembly it
// references (Notifications). Scoped lifetime matches the per-scope DbContext the handlers depend on,
// mirroring the gateway's MediatorConfiguration.
[assembly: MediatorOptions(Namespace = "Talim.Erp.Modules.IntegrationTests", ServiceLifetime = ServiceLifetime.Scoped)]
