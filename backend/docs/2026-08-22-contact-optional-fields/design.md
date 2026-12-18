## The domain

`Contact.Create(name, nowUtc, email, phone)` is the whole required core. `ContactType` and `PreferredChannel`
become nullable SmartEnum references; `CountryId` and `CityId` become `Guid?`.

`SetLocation(Guid? countryId, Guid? cityId)` refuses a city without a country. It keeps
`Guard.Against.Default` for values that are present — optional means absent, not `Guid.Empty`. That distinction
matters: an empty Guid arriving from a client is a bug in the client, and letting it through as "no country"
would store a silent lie.

## The wire contract

`CreateContactRequest` becomes an envelope:

```csharp
public sealed record CreateContactRequest(IReadOnlyList<CreateContactItem>? Contacts);
```

The list is nullable so a missing `contacts` property fails in the validator with a readable message rather
than throwing inside the rules.

`CreateContactCommand` takes the same shape with its own item type — the slice owns its inbound shape
(`AGENTS.md` §3) and the endpoint translates between the two, following the ratings endpoint's `using` alias
where both names are in scope.

**This is a breaking reshape of a published contract**, on the same route constant, with no version and no
accept-both window. Four response records also lose non-null guarantees. It is safe only because the ERP
frontend is the sole consumer and ships alongside. Anything built against the previous contract outside this
repository would break — silently on the response shape.

## Batch semantics

- **All or nothing.** If any entry is refused, none is created.
- **At most 50** per submission; at least one.
- **Errors are addressed to the entry that caused them** — `Contacts[2].Email`, not `Email`. On a five-row form
  an unindexed message is unusable. This comes from
  `RuleForEach(c => c.Contacts).SetValidator(new CreateContactItemValidator())`.
- **No email address may appear twice**, compared case-insensitively. The message names the offending
  addresses, not merely the rule — telling a client that "an email is repeated" on a twenty-row payload leaves
  it to find which.
- **`Location` names the collection**, `/api/contacts`. A batch has no single created resource, and naming one
  of five would be a lie about the other four.
- The response carries every contact created, in submitted order.

`Contacts` is validated with `Cascade(CascadeMode.Stop)` across `NotNull` and `NotEmpty`. Without it a null
property fails both rules and the response carries two messages for one mistake — `WithMessage` binds only to
the rule before it, so a single trailing message leaves FluentValidation's default alongside the custom one,
and giving both rules the same message only turns that into the same sentence twice.

## The two collapsed lookups

The real work in the handler is not the loop.

**Reference validation.** Run per entry, a batch of fifty would cost up to two hundred round trips —
`AllExistAsync` for countries, `ExistsInCountryAsync` for cities, `AllExistAsync` for languages, `ExistsAsync`
for the partner. Each is collapsed to one query over the batch's distinct values, before any `AddAsync`.

The city check collapses over distinct `(cityId, countryId)` **pairs** rather than a distinct city id set: a
city is only valid relative to a country, so a distinct-id collapse would validate the wrong thing. An
`unknownCountries` set skips the city check for entries whose country already failed, so one bad country
produces one error rather than two.

Every collapse preserves **which entry** a failure belongs to. A batched check that reports "one of these ids
does not exist" without naming the entry throws away the indexing the validator exists to provide.

**Name resolution.** `ResolveNamesAsync` resolves country, city and partner names through
`ResolveForListAsync`, then languages separately through `ILanguageRepository.ListByIdsAsync`. The list
resolver deliberately excludes language names — a list row never shows one — and widening it would charge every
list-page caller for a lookup they do not use.

That leaves language resolution living in two places, which is a real cost. A batch overload on the resolver
would keep one home for it and is the better shape; it was deferred rather than folded into this change.

## Statistics

Each newly-optional axis gains an `Unspecified` bucket, counted in the existing single scan through
`CountByAsync`.

Closed axes (contact type, preferred channel) place `Unspecified` **last** and always include it, zero or not —
a closed axis that omits a bucket makes a lookup miss ambiguous between "none" and "the enum gained a member".
The open axis (country) places it **first** and omits it at zero, because an open axis is ordered by count and
a zero row would be noise.

## The preferred-channel reversal

The previous `contact-api` requirement made the preferred channel mandatory on edit, with a stated reason:

> defaulting it would silently reset a contact's preference

That failure mode is now the behaviour. `UpdateContactCommandValidator` accepts an absent channel on a
full-replace update, and an absent value clears the stored preference.

**This is deliberate, and it follows from making the field optional at creation.** A contact created without a
channel cannot be edited at all under a rule that demands one — the user would be forced to invent a preference
in order to correct a typo in a phone number. The alternative, treating absent as "leave alone" on a
full-replace endpoint, would make this one field behave unlike every other field on the same write, which is
the kind of exception that produces bugs years later.

The cost is real and accepted: a client that omits the field where it previously would have been rejected now
clears data instead. The only consumer is the ERP frontend, which sends the field.

This is the decision in the change most likely to be argued with. It is recorded here rather than in a code
comment so that it can be.

## Migration

Two migrations, both nullability only:

- `20260822085414_MakeContactTypeAndChannelOptional`
- `20260822215318_MakeContactLocationOptional`

Their `Down` methods backfill explicitly — `'Other'` for contact type, `'Email'` for preferred channel — rather
than using `defaultValue: ""`. An empty string parses as neither SmartEnum, so a revert would stamp rows with a
value that throws on the next read.

## Testing

Validator: a batch of one behaves identically to the old singular payload; an empty batch and a null `contacts`
are each rejected with exactly one message; fifty pass and fifty-one are rejected; a malformed email in the
third entry produces `Contacts[2].Email` and the other four produce none; two entries sharing an email are
rejected with both named.

Handler: five valid contacts are all created in submitted order; **one invalid entry among five leaves zero
contacts in the database** — the assertion that matters most, and the one a loop saving per iteration would
fail.

`ci.yml` filters with `FullyQualifiedName!~IntegrationTests`, so the new persistence and statistics tests do
not run in CI.

## Out of scope

- Any uniqueness constraint on contact email in the database.
- A CSV or paste-a-list import.
- Surfacing incomplete contacts anywhere — still the obvious next piece of work.
- A batch overload on `IContactCatalogueNameResolver`, discussed above.
