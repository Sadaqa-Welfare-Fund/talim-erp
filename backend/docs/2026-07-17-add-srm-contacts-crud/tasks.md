## 1. Persistence mapping

- [x] 1.1 Create `Infrastructure/Persistence/Configurations/ContactConfiguration.cs`: `ToTable("Contacts")`, `HasKey(c => c.Id)`, `Name` max 300 required, `JobTitle` max 200, `City` max 120 required, `HasIndex` on `Name` and `Status`, `Ignore(c => c.DomainEvents)`
- [x] 1.2 Map the value objects: `Email` (max 256) and `Phone`/`Whatsapp`/`EmergencyContact` (max 64) with `HasConversion(v => v.Value, s => EmailAddress.Create(s) / PhoneNumber.Create(s))`; `Email` and `Phone` required, the other two optional
- [x] 1.3 Map the SmartEnums by name — `Status`, `ContactType`, `PreferredChannel` — with `HasConversion(s => s.Name, v => X.FromName(v, ignoreCase: true))`, max 30, required. By name and not by ordinal, so a reordered enum cannot reinterpret stored rows
- [x] 1.4 Map `CountryId`: required, `HasOne<Country>().WithMany().HasForeignKey(c => c.CountryId).OnDelete(DeleteBehavior.Restrict)`, `HasIndex`
- [x] 1.5 Map `PartnerId`: `HasOne<Partner>().WithMany().HasForeignKey(c => c.PartnerId).OnDelete(DeleteBehavior.SetNull)`, `HasIndex`. Leave `Partner.PrimaryContactId` untouched — a key both ways would close a reference cycle; comment the decision here where the next reader will look for it
- [x] 1.6 Map the languages **through the navigation**: `HasMany(c => c.Languages).WithOne().HasForeignKey("ContactId").OnDelete(DeleteBehavior.Cascade)` plus `Navigation(c => c.Languages).HasField("_languages").UsePropertyAccessMode(PropertyAccessMode.Field)`. Not by backing-field name: same table, same keys, same cascade, but the provider cannot translate a predicate over it — carry the `PartnerConfiguration` comment's reasoning
- [x] 1.7 `Ignore(c => c.LanguageIds)` — an in-memory projection, not a column
- [x] 1.8 Map `_additionalEmails` and `_additionalPhones` as jsonb with a `ValueComparer`, mirroring `MapBankAccounts`: `HasColumnName("AdditionalEmails"/"AdditionalPhones")`, `HasColumnType("jsonb")`, `HasDefaultValueSql("'[]'::jsonb")`, serializing the value-object values and rebuilding through their factories; `Ignore` both public accessors
- [x] 1.9 Create `ContactLanguageConfiguration`: `ToTable("ContactLanguages")`, `HasKey("ContactId", nameof(ContactLanguage.LanguageId))`, `HasOne<Language>().WithMany().HasForeignKey(cl => cl.LanguageId).OnDelete(DeleteBehavior.Restrict)`, `HasIndex(cl => cl.LanguageId)`
- [x] 1.10 Add `DbSet<Contact> Contacts => Set<Contact>()` to `SrmDbContext`
- [x] 1.11 Generate the migration: `EF_DESIGN_DB_PASSWORD=<local-pg-pw> dotnet ef migrations add AddContacts --project Services/Talim.Erp.Srm/Talim.Erp.Srm.csproj --startup-project Talim.Erp.ApiGateway/Talim.Erp.ApiGateway.csproj --context SrmDbContext --output-dir Infrastructure/Persistence/Migrations`. Read the generated SQL and confirm two tables, the three FKs and the jsonb defaults; if the password is unavailable, pause rather than guess

## 2. Repository

- [x] 2.1 Create `Application/Contracts/Persistence/IContactRepository.cs` : `IRepository<Contact>, IReadRepository<Contact>` with `Task<Contact?> GetWithReferencesAsync(Guid id, CancellationToken)`; carry `IPartnerRepository`'s XML doc reasoning for why it is not an override of `GetByIdAsync` — that resolves to `FindAsync` and silently returns the root alone
- [x] 2.2 Create `Infrastructure/Repositories/ContactRepository.cs` : `EfRepository<SrmDbContext, Contact>`, implementing `GetWithReferencesAsync` via `FirstOrDefaultAsync(new ContactByIdSpecification(id), ct)`
- [x] 2.3 Add `Task<bool> ExistsAsync(Guid id, CancellationToken)` to `IPartnerRepository` + `PartnerRepository`, mirroring the catalogue repositories' signature. "Does this partner id exist?" is a Partners rule and belongs on the Partners repository, not in a Contacts slice
- [x] 2.4 Register `AddScoped<IContactRepository, ContactRepository>()` in `SrmModuleExtensions`

## 3. DTOs and mappers

- [x] 3.1 Create `Application/DTOs/ContactDto.cs` — the full contact, using `CatalogueRefDto` (`{ id, name }`) for the country and each language, as `PartnerDto` does
- [x] 3.2 Create `Application/DTOs/ContactListItemDto.cs` — what a list row shows, including the country ref
- [x] 3.3 Create `Application/Features/Contacts/Mappers/ContactMappers.cs` (`internal static`): `ToDto`, `ToListItemDto`, and the per-value converters `ToEmail`, `ToPhone`, `ToContactType`, `ToContactStatus`, `ToContactChannel`. No construction bag — the factory takes an explicit core and the setters do the rest
- [x] 3.4 Create `ContactCatalogueNames` + `IContactCatalogueNameResolver` + `ContactCatalogueNameResolver`, mirroring the Partner resolver: `ResolveAsync` resolves the country and the languages; `ResolveForListAsync` resolves **only** the countries, `CountryId` being a scalar column so the list touches no link table and its SQL shape holds
- [x] 3.5 Register `AddScoped<IContactCatalogueNameResolver, ContactCatalogueNameResolver>()` in `SrmModuleExtensions`

## 4. Create slice

- [x] 4.1 Create `Application/Features/Contacts/Commands/CreateContact/CreateContactCommand.cs` : `IRequest<Result<ContactDto>>, ITransactional`, carrying the required core plus the optional profile and an optional initial status. This slice owns its own input shape — it does not share one with the update
- [x] 4.2 Create `CreateContactCommandValidator`: name required/max 300, city required/max 120, email and phone format via `EmailAddress.TryCreate` / `PhoneNumber.TryCreate`, country id required, contact-type and status membership, empty language ids rejected
- [x] 4.3 In the validator, restrict the preferred channel to `{Email, Phone}` with an explicit message. This is what produces the 400; the factory's guard is the backstop for a caller that skips the pipeline — the same division as `Serves` in the partner's program-area judgements
- [x] 4.4 Create `CreateContactCommandHandler`: verify reference existence in a fixed order via `ICountryRepository.ExistsAsync`, `ILanguageRepository.AllExistAsync`, `IPartnerRepository.ExistsAsync`, returning `Result.Invalid` naming the first field that fails — mirroring `CreatePartnerCommandHandler.ValidateCatalogueReferencesAsync`
- [x] 4.5 In the handler, build the aggregate: `Contact.Create(core, timeProvider.GetUtcNow(), …)` then the focused setters; persist via the repository; resolve names and return the DTO

## 5. Read slices

- [x] 5.1 Create `Application/Features/Contacts/Queries/GetContact/` — query + handler using `GetWithReferencesAsync`, `Result.NotFound()` when absent, names resolved via `ResolveAsync`
- [x] 5.2 Create `Application/Features/Contacts/Queries/ListContacts/` — query carrying search, status, contact type, country ids, language ids, partner id, page number and size
- [x] 5.3 In the list handler, use the existing `ContactsListSpecification` (do not rewrite it) for the page, and the same spec for the count — Ardalis evaluates criteria-only when counting, so the count reflects the filter and ignores the page window
- [x] 5.4 Resolve list names with `ResolveForListAsync` and return the page plus the total count

## 6. Write slices

- [x] 6.1 Create `Application/Features/Contacts/Commands/UpdateContact/UpdateContactCommand.cs` : `IRequest<Result<ContactDto>>, ITransactional` — full replace, carrying `Id`. Its own input shape, not the create's: the two diverge by design. Status is absent from it
- [x] 6.2 Create `UpdateContactCommandValidator`: the create's stateless rules, except the preferred channel is **required** here and accepts all three. An omitted preference cannot be cleared (non-nullable) and defaulting it would silently reset a WhatsApp preference — the situation that makes `DueDiligenceStatus` required on the partner's compliance command
- [x] 6.3 Create `UpdateContactCommandHandler`: load via `GetWithReferencesAsync` (never `GetByIdAsync` — a full-replace write against an unloaded collection erases it silently), verify reference existence as the create does, apply the focused setters, return the DTO
- [x] 6.4 Create `Application/Features/Contacts/Commands/ChangeContactStatus/` — command (`Id`, target status name) + validator (membership) + handler dispatching to `Activate` / `Deactivate` / `Suspend`; load with `GetWithReferencesAsync` so the response carries the references, and let `BusinessRuleViolationException` become the 400 through the pipeline

## 7. Api surface

- [x] 7.1 Create `Shared/Talim.Erp.ApiContracts/Srm/Constants/ContactApiRoutes.cs`: `Base = "/api/contacts"`, `Create`, `Get = "{Base}/{{id}}"`, `List`, `Update = "{Base}/{{id}}"`, `ChangeStatus = "{Base}/{{id}}/status"`
- [x] 7.2 Create the request/response contracts: `CreateContactRequest`, `UpdateContactRequest`, `ChangeContactStatusRequest`, `ContactResponse`
- [x] 7.3 Add `Contacts.Read = "srm:contacts.read"` and `Contacts.Manage = "srm:contacts.manage"` to `SrmPermissions`
- [x] 7.4 Declare both keys in `SrmPermissionManifest` ("View contacts", "Create and manage contacts"). Mandatory: `Policies(PermissionPolicy.For(...))` is a runtime call no static check can see, so the manifest is the only place `PermissionKeyConsistencyTests` can verify the key
- [x] 7.5 Create the five endpoints under `Api/Endpoints/Contacts/`: POST create, GET by id, GET list, PUT update, PUT status. Gate reads with `Contacts.Read` and writes with `Contacts.Manage` via `PermissionPolicy.For(...)`, avoiding the `Permissions` name collision documented in AGENTS.md. Map failures with `result.ExecuteFailureAsync(HttpContext)` — never a hand-rolled switch. Request→command mapping stays inline in the endpoint

## 8. Catalogue directory

- [x] 8.1 Add `contactType`, `contactStatus` and `contactChannel` to the `Catalogues` dictionary in `GetCataloguesEndpoint`, beside the other SmartEnum entries, using the existing `Project<T>(IReadOnlyCollection<T>) where T : ICatalogue` overload — no query, the members being defined in code
- [x] 8.2 Update the endpoint's XML doc: it currently says "five of the nine" hit the database and enumerates the SmartEnum-sourced catalogues; both are now wrong

## 9. Verification

- [x] 9.1 Run `dotnet build Talim.Erp.slnx` — 0 warnings. Build the **solution**, not the module: the Mediator generator's `MSG0005` for a message without a handler only surfaces at the gateway, and every new command/query here needs its handler
- [x] 9.2 Run `dotnet test Talim.Erp.slnx` — all green, including `PermissionKeyConsistencyTests` and `Domain_layer_has_no_infrastructure_dependencies`
- [x] 9.3 Confirm no handler depends on a raw `IRepository<T>` / `IReadRepository<T>` — always the bespoke interface (AGENTS.md rule #4)
- [x] 9.4 Confirm no Application or Infrastructure code reads the clock directly; `TimeProvider.GetUtcNow()` only
- [x] 9.5 Read the generated migration and confirm it alters no existing table and drops nothing

## 10. Integration tests (real Postgres — these are the point of the change)

- [x] 10.1 Create `ContactPersistenceTests` mirroring `PartnerPersistenceTests`: full round-trip, SmartEnums stored by name, value objects rebuilt, jsonb collections surviving, the `ContactLanguages` rows written
- [x] 10.2 Add FK behaviour tests: an unknown country id fails the write; a referenced country cannot be deleted; a referenced language cannot be deleted; deleting a partner clears its contacts' link (SET NULL); deleting a contact removes its link rows (cascade)
- [x] 10.3 Create `ContactsListSpecificationTests` in the Infrastructure test project, mirroring `PartnersListSpecificationTests` — this proves traps 1 and 2 through real SQL: the predicate over `c.Languages` translates, two language ids AND, two country ids OR and the multi-country page is not empty. The unit test proves the meaning; only this proves the translation
- [x] 10.4 Create `ContactUpdatePersistenceTests` mirroring `PartnerUpdatePersistenceTests` — trap 3: a full replace persists the link changes, and an update touching no languages leaves them intact
- [x] 10.5 Create `ContactHandlerPersistenceTests` mirroring `PartnerHandlerPersistenceTests` — the handlers against a real repository and a real database. `partner-aggregate-loading` states that this is the test that would have caught the Partner trio and that its absence is why nothing did. Cover create, get, update and status, asserting each response carries its references
- [x] 10.6 Add the validator unit tests to `Talim.Erp.Srm.Application.UnitTests`, mirroring the partner validators: preferred-channel rules on create and update, format rules, membership rules
