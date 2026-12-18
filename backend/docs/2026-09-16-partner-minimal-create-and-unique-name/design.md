# Minimal partner create, and a unique partner name — backend design

**Date:** 2026-09-16
**Spec:** `docs/superpowers/specs/2026-09-16-partner-minimal-create-and-unique-name-design.md`
**Plan:** `docs/superpowers/plans/2026-09-16-partner-minimal-create-and-unique-name.md`

The superpowers spec is the authority for the decisions. This document records what the backend actually
required, including the three things that only became visible once the code was written.

## The required core

`name`, `partnerTypeId` and `email` in both write slices. The phone, the website, the address, the country and
program-area lists, the recommendation summary, the red flags and the bank accounts are all optional.

`CreatePartnerCommandValidator` and `UpdatePartnerCommandValidator` must agree on this, and on every other
profile rule, because the profile write is a FULL REPLACE: if only create were relaxed, a partner recorded from
its core alone could never be saved again. The rules stay duplicated — the repository duplicates them between
create and update everywhere, including contacts, and a slice owns its inbound shape — but
`PartnerProfileRuleConsistencyTests` now runs every case through both validators and compares the set of fields
that complained. That test is the whole reason this change can relax a rule in two places without the two
drifting.

## The address is optional and partial

Line 1 and the country are the anchor; the city is not. The trigger is ANY of the six address fields, not line 1
alone, so a request carrying only a postal code is answered with the missing anchor rather than being quietly
reduced to no address at all. A city still requires its country; the reverse is fine, which is the rule the
contacts module already states for its own location.

The value object keeps its invariants: `Address.Create` still guards `line1` and `countryId`, and only `CityId`
became `Guid?`. That is what keeps "no address" and "an address nobody finished" distinguishable —
`PartnerMappers.ToAddressDto`'s null branch and the DTO's `AddressDto?` stay meaningful, and an all-null
`Address` is not representable.

## `Partners.AddressCityId` carried a stale DEFAULT

**This is the finding that cost the most, and it is a schema defect that predates this change.**
`20260806110823_AddCityCatalogueAndReferences` added the column as NOT NULL to a populated table, so EF gave it
`DEFAULT '00000000-0000-0000-0000-000000000000'`. Making a column nullable does NOT drop its default, so the
default survived every subsequent migration.

It was harmless while a partner always carried an address: the column then always travelled in the INSERT. It
stops being harmless the moment one does not. For an optional owned type, EF omits every address column when the
`Address` is absent — so Postgres applies the column default, writes the empty Guid into a foreign key, and the
insert dies with `23503` against `FK_Partners_Cities_AddressCityId`. The integration test
`Partner_WithNoPhoneAndNoAddress_RoundTripsAsAbsent` is what surfaced it, and it is the only statement in the
migration that is not generated:

```csharp
migrationBuilder.Sql("ALTER TABLE \"Partners\" ALTER COLUMN \"AddressCityId\" DROP DEFAULT;");
migrationBuilder.Sql("ALTER TABLE \"Partners\" ALTER COLUMN \"AddressCountryId\" DROP DEFAULT;");
```

`AddressCountryId` carries no default today. It is dropped anyway because this migration's own `Down()` sets one
on the way back, so without it the pair would be asymmetric across a rollback and the next forward run would
reintroduce exactly this defect.

The diagnosis is worth recording because the first hypothesis was wrong, and the wrong one pointed at the
design: the failure looked like EF refusing to treat an owned type as optional when it holds required
properties, which would have forced either a separate table for the address or a weakened value object. Logging
the generated SQL settled it — the INSERT does not mention a single address column, so EF's handling of the
optional owned type was correct all along and the database was applying a default.

## Unique name

`NormalizedName` is a stored computed column holding `lower("Name")` with a unique index, the pattern eleven
catalogue configurations already use. `Partners.AddressCityId`'s sibling `IX_Partners_Name` is **kept** —
unlike the catalogues, whose name index was unique and therefore duplicated the new one, this one is not and it
carries the partners list's ordering, which `PartnersListSpecification` relies on for both its `name` arm and
its `default` arm. The comment there that described that index as non-unique was corrected, because the name is
no longer shareable and the reasoning for the tie-break changed.

`PartnerByNameSpecification` is the one lookup, in `Domain/Partners/Specifications/`, used by both slices. It
uses `ToLower()` on the column so Npgsql translates it to `lower("Name")` — the exact expression the index is
built on. The update path excludes the partner itself, without which every ordinary save would find the partner
it is editing and call it a duplicate.

The name check runs **before** the catalogue reference checks on create: a duplicate name is the likeliest mistake
and the only one that lands on a field the user typed.

### The race is deliberately untranslated

The check is check-then-insert. Two simultaneous creates with the same name both pass it and the second violates
the index, surfacing as a `DbUpdateException` and therefore a `500`. SRM translates none of this today and the
catalogue precedent lives with the same gap.

Translating it was considered and rejected: the violation happens inside the `TransactionBehavior` transaction,
and in Postgres a failed statement leaves that transaction aborted, so committing afterwards may fail. That
claim cannot be settled by reading — only by writing the catch and proving with a test that the transaction still
closes cleanly. Doing that inside this change would mean building on an unverified assumption. A 500 on a
millisecond-wide race is the accepted cost.

## What was not done

- No change to `status` at create. The API still accepts `Draft` or `Active`; the form still sends `Draft`.
- No primary contact at create. Still unscheduled.
- `dueDiligenceStatus` remains required on the compliance endpoint. Only the create surface lost it.
- No consolidation of the duplicated validation rules into a shared home. That is a repository-wide convention
  question, not this feature's.
