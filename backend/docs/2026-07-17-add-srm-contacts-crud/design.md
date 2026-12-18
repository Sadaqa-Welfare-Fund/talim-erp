## Context

`rebuild-srm-contacts-domain` delivered the aggregate, its specifications and its unit tests, and stopped at
the Domain boundary. Everything below it is missing: no table, no repository, no handler, no endpoint.

The aggregate was shaped for this change. `Contact` already exposes `Languages` (a navigation) *and*
`LanguageIds` (a projection), and `ContactByIdSpecification` already carries its `Include`. Those exist because
of three requirements that were pinned as spec and could not be verified:

| Trap | Where it lives | How it fails |
|---|---|---|
| Map through the navigation, not the backing field | `ContactConfiguration` | Filters silently mis-translate |
| Ignore the id projection | `ContactConfiguration` | Runtime throw / client-side evaluation |
| Load references before a full-replace write | `IContactRepository` + handlers | References erased silently |

None throws at compile time. Each surfaces as wrong data. This is not hypothetical: all three were violated at
once, invisibly, for the whole life of the Partner feature — see `partner-aggregate-loading`, whose closing
requirement (cover the handler against a real repository and a real database) exists precisely because its
absence is why nothing caught them.

The SRM integration tests run against **real Postgres** via Testcontainers
(`new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString())`), not SQLite. So the SQL
translation, the jsonb converters and the full-replace round-trip are all provable in this change. That is what
makes the bundle coherent rather than merely large.

## Goals / Non-Goals

**Goals:**
- Contacts is reachable: create, read, list with filters, full-replace edit, lifecycle transition.
- The EF mapping is proven correct against real Postgres, trap by trap, not asserted correct.
- The mapping mirrors `PartnerConfiguration` wherever the shapes agree, and diverges only where a contact
  genuinely differs from a partner.
- Build clean (0 warnings) and all tests green.

**Non-Goals:**
- Deleting a contact. Not requested; `Contact` is not `ISoftDelete`, and adding it is a modelling decision, not
  a CRUD gap.
- The M2M partner↔contact the schema foresees. The link stays 1:N.
- Re-opening the Domain. The aggregate, its enums and its specifications are used as they are.
- A foreign key on `Partner.PrimaryContactId` — see the cycle decision below.

## Decisions

### Decision: A foreign key on `Contact.PartnerId` only — not on `Partner.PrimaryContactId`

The two aggregates point at each other: `Contact.PartnerId` names the partner a contact belongs to, and
`Partner.PrimaryContactId` names the contact a partner fronts. Today only one of those can have a foreign key,
because until this change there was no `Contacts` table — `PartnerConfiguration` maps `PrimaryContactId` as a
bare property (`builder.Property(p => p.PrimaryContactId);`), no FK.

Now that both tables exist, adding the second FK becomes possible and is still wrong:

```
   Partners ──PrimaryContactId──▶ Contacts
      ▲                              │
      └──────────PartnerId───────────┘
```

A reference cycle. Postgres will accept it, but every insert then has an ordering problem — neither row can be
written first without a deferred constraint — and the migration gets fragile for a link nobody has asked to
tighten.

So: `Contact.PartnerId` gets `HasOne<Partner>().WithMany().HasForeignKey(c => c.PartnerId).OnDelete(SetNull)`,
which is what the aggregate's own doc comment already promises ("Optional (SET NULL on partner delete)").
`Partner.PrimaryContactId` stays exactly as it is.

This is also the honest reading of the standing decision. "Keep the link as-is" was decided when the two-sided
link was raised; adding an FK to the other side would be changing it. Coherence between the two sides remains an
application-layer concern, as it is today.

*Alternative considered — FK both ways with a deferred constraint.* Rejected: it buys referential integrity for
a field nothing currently reads, at the cost of insert-ordering complexity in every future write path.

*Alternative considered — drop `PrimaryContactId`.* Rejected: out of scope, and it is a real fact about a
partner.

### Decision: `ExistsAsync` goes on `IPartnerRepository`, not in the Contacts slice

Creating or updating a contact validates that its `PartnerId` exists. The check is stateful, so it cannot live
in FluentValidation, and it belongs in the handler.

The question "does this partner id exist?" is a **Partners** rule. AGENTS.md is explicit: a rule shared across
slices belongs to the aggregate that owns it, reached through that aggregate's bespoke repository — "'Does this
country id exist?' is a Countries rule, not a Partner one". Two contact slices need this answer; both get it
from `IPartnerRepository.ExistsAsync`, mirroring the signature the catalogue repositories already expose.

*Alternative considered — a helper in the Contacts feature folder.* Rejected by the same rule: it would park a
Partners rule in a Contacts slice, and the second slice needing it would either duplicate it or reach across.

### Decision: The name resolver resolves countries for the list, languages only for a single contact

`IContactCatalogueNameResolver` mirrors `IPartnerCatalogueNameResolver`'s two-method shape, and for the same
reason.

`ResolveAsync` (a full contact) resolves the country and the languages. `ResolveForListAsync` (a page) resolves
**only the countries** — `CountryId` is a scalar column on `Contacts`, so resolving it joins no link table and
the list's SQL shape is unchanged. Resolving language names for a list would mean touching `ContactLanguages`
for every row, which is work the list result does not show.

Both do it in a fixed number of queries for the whole page, not per row: the ids collapse to the handful of
values in use.

### Decision: `PreferredChannel` is optional on create and required on the PUT

Carried from `rebuild-srm-contacts-domain`'s design, and now reaching the wire.

On create it is restricted to `{Email, Phone}` and defaults to Email — those are the two required channels, so
they are the only ones a newborn contact is guaranteed to carry. The **validator** is what produces the 400; the
factory's guard is the backstop for any caller that skips the pipeline. This mirrors how `Serves` is rejected in
`ProgramAreaJudgements`: the rule is stated in both places, and each place has a different job.

On the PUT it is **required** and accepts all three. An omitted preference cannot be "cleared" — the field is
non-nullable — so defaulting it would silently reset a contact's WhatsApp preference to Email whenever a client
forgot the field. That is `DueDiligenceStatus`'s exact situation on `UpdatePartnerComplianceCommand`, required
for that reason: it is the field whose default would erase work rather than restate an opinion.

### Decision: One full PUT, with status on its own endpoint

Partner's update is sliced into five write surfaces, and the axis is not permission — `UpdatePartner`,
`UpdatePartnerCompliance` and `ChangePartnerStatus` all sit behind `srm:partners.manage`. The axis is
authorship: what the partner *is* versus what we *make of it* (risk, red flags, judgements), plus the auditable
acts. Merging them would let one author overwrite another's statement.

A contact has no second author. Name, job title, location, channels, languages, type, partner link — all are
"what the contact is". So one full-replace PUT, and no compliance surface.

Status stays out of it, on `PUT /contacts/{id}/status`. Lifecycle is a guarded state machine; a PUT carrying
`status: "Active"` — a field the client got from a GET and never touched — would either revive a Suspended
contact by accident or force the handler to compare-and-ignore, which is the state machine leaking into the
mapper.

### Decision: The additional emails and phones are jsonb, and stay unfilterable

They follow `BankAccounts`: `Property<List<T>>(field).HasColumnName(...).HasConversion(serialize/deserialize)
.HasColumnType("jsonb").HasDefaultValueSql("'[]'::jsonb")` with a `ValueComparer`, and the public accessor is
`Ignore`d.

They are secondary contact details nobody filters on. If a requirement to filter them appears, they become link
entities — and that is a migration, which is the honest price rather than a reason to over-build now.

### Decision (discovered): a test that calls a handler must close the unit of work itself

Not planned — found by ten failing tests that all looked like a mapping bug and were not.

`EfRepository.SaveChangesAsync` is a **no-op by design**: `AddAsync`/`UpdateAsync`/`DeleteAsync` only *stage*
entities in the change tracker, and the real save plus commit is owned by `TransactionBehavior`, which runs in
the Mediator pipeline for `ITransactional` commands. A test that calls a handler directly bypasses the
pipeline, so nothing is ever written — the assertions then read a database that was never touched.

A probe made it unambiguous: the aggregate held `[kept, added]` in memory while the table still held
`[dropped, kept]`. The write was correct and simply never happened.

So the integration tests call `context.SaveChangesAsync()` after each handler, emulating the boundary the
behavior owns. `PartnerHandlerPersistenceTests` already carries a helper for exactly this, with the warning
attached: *"a test that skips this asserts on nothing."*

Worth writing down because the failure mode is maximally misleading: the symptom is "the mapping doesn't
persist", the cause is "the test never saved", and every affected test points at the wrong file.

### Decision (discovered): `NotEmpty()` does not reject `Guid.Empty` on a `Guid?`

`RuleFor(c => c.CountryId).NotEmpty()` was wrong. FluentValidation's `NotEmpty` compares against
`default(TProperty)`, and for a `Guid?` that is `null` — so `Guid.Empty` passes validation and reaches the
aggregate, where `Guard.Against.Default` rejects it as a *domain exception* rather than a validation error
naming the field. The rule now spells out both cases:

```csharp
RuleFor(c => c.CountryId).Must(id => id is { } value && value != Guid.Empty)
```

The same shape exists on the partner's `PartnerTypeId` (`Guid?` guarded with `NotEmpty()`), so it is likely
latent there too. Left alone deliberately — it is outside this change's scope, and worth its own.

## Risks / Trade-offs

**This is a large change and the user reverts bundles wholesale** → It was scoped as one deliberately: an EF
configuration with no handler cannot be verified, which is precisely the deferred risk the previous change
flagged. Splitting it would ship unprovable mapping. Mitigation: the task list is ordered so each group leaves
the build green, and the traps are covered by their own named tests — a reviewer can read the integration tests
alone and see whether the mapping is right.

**The three traps fail silently, and the tests are the only thing standing between them and production** →
Mitigation: each trap has a dedicated integration test against real Postgres, each mirroring an existing Partner
test that exists for the same reason. `ContactHandlerPersistenceTests` is the non-negotiable one:
`partner-aggregate-loading` states plainly that a handler test against a real repository and a real database is
what would have caught the Partner trio, and that its absence is why nothing did. If time pressure appears, this
is the last test to cut, not the first.

**A `Contacts.Manage` key that the manifest does not declare passes review and fails the arch test** →
`PermissionKeyConsistencyTests` checks the manifest, and `Policies(PermissionPolicy.For(...))` calls in
`Configure()` are runtime and not statically reflectable, so the manifest is the only place the key is
verifiable. Mitigation: the manifest entry is a task in the same group as the permission constants, not an
afterthought.

**Every new command/query needs its handler in this change or the build fails** → The Mediator generator
rejects any message without a registered handler (`MSG0005`), and the error surfaces only on a full-solution
build — the module project alone compiles clean and gives false confidence. This bit the previous change.
Mitigation: five features means five handlers, and verification builds the solution, not the module.

**The migration cannot be generated without a database password** → `EF_DESIGN_DB_PASSWORD` is required by the
design-time factory, which fails fast by design. Mitigation: the task states the full command; if the value is
not available to the agent, the migration step pauses for the user rather than being guessed at.

**`ContactsListSpecification` is already written and unit-tested in memory, but its SQL translation is unproven**
→ In-memory evaluation and Postgres translation are different questions; a predicate over `c.Languages` that
passes in memory can still fail to translate. Mitigation: `ContactsListSpecificationTests` in the Infrastructure
test project re-asserts the same semantics through real SQL. If the two disagree, the mapping is wrong, which is
exactly what the test is for.
