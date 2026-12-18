## Slices

Shipped on one branch, no commits.

### The table accepts the minimum

- [x] `Address.CityId` becomes `Guid?`; `Address.Create` drops the city guard, keeps line 1 and the country
- [x] `Partner.Phone` and `Partner.Address` become nullable; `Create` and `SetContactDetails` accept absence
- [x] `PartnerConfiguration`: `Phone` loses `.IsRequired()`, the address navigation stops being required, and
      `NormalizedName` is added as a stored computed column with a unique index
- [x] `IX_Partners_Name` kept, with the reason it differs from the catalogue configurations
- [x] One migration, `MakePartnerContactOptionalAndEnforceUniqueName`, plus the two hand-written
      `DROP DEFAULT` statements for the stale city default
- [x] `AddressDto.City` and `AddressResponse.City` become nullable — a present address need not have a city
- [x] `IPartnerCatalogueNameResolver` stops feeding null ids into the name lookups
- [x] `PartnersListSpecification`'s sort comment corrected; the name is no longer shareable
- [x] The three `PartnerTestData` fixtures stop describing the phone and the address as required

### The required core, in both validators

- [x] Both validators: phone optional but still format-checked, address optional and partial with line 1 and the
      country as its anchor, the city optional
- [x] `HasAnyAddressPart` in each validator's own shape, triggering on any of the six fields
- [x] `PartnerProfileRuleConsistencyTests` pinning the two slices together

### The name check

- [x] `PartnerByNameSpecification`
- [x] `CreatePartnerCommandHandler`: the name check first, then the catalogue references, then absence-aware
      phone and address construction
- [x] `UpdatePartnerCommandHandler`: the same check with the self-exclusion, before any mutation

### Tests

- [x] `AddressTests`: the city is optional, line 1 and the country are not
- [x] `PartnerTests` and `PartnerUpdateTests`: a partner from its core alone, and clearing the phone and address
- [x] `PartnerPersistenceTests`: absent contact details, a partial address, and an address cleared by update
- [x] `PartnerNameUniquenessPersistenceTests`: the constraint, and the case that proves it is equality and not
      substring matching
