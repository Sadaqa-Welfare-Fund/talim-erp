## Slices

Shipped as PR #41, `feat/contact-optional-fields`, the top of a four-PR stack.

### Making the fields optional

- [x] `Contact.Create(name, nowUtc, email, phone)`; `ContactType`, `PreferredChannel`, `CountryId`, `CityId`
      nullable
- [x] `SetLocation(Guid?, Guid?)` refuses a city without a country, keeps `Guard.Against.Default` for present
      values
- [x] `ContactConfiguration` drops four `.IsRequired()`
- [x] Two migrations, nullability only, with explicit `Down` backfills
- [x] `ContactsListSpecification` handles the nullable country filter
- [x] `CountByAsync<TKey>` and the three `Unspecified` scalars in the existing single scan
- [x] `GetContactStatisticsQueryHandler` — `WithUnspecifiedLast` for closed axes, `WithUnspecifiedFirst` for
      the open one

### Creating several at once

- [x] `CreateContactRequest` becomes an envelope carrying `CreateContactItem`
- [x] `CreateContactCommand(IReadOnlyList<CreateContactItem>)`, still `ITransactional`
- [x] `CreateContactItemValidator` under `RuleForEach`; envelope rules for null/empty, the 50 cap and repeated
      emails
- [x] Handler validates every reference for the whole batch before any `AddAsync`
- [x] `ResolveNamesAsync` — one lookup per catalogue rather than one per contact
- [x] Endpoint returns `Created<IReadOnlyList<ContactResponse>>` with `Location` on the collection

### Frontend

- [x] `contact-form.ts` extracted, mirroring `partner-form.ts`
- [x] `ContactCreateModal` rebuilt as a repeater
- [x] `useContactStore.create(payloads[])`
- [x] `unlinkFromPartner` fixed — `cityId`, `countryId` and `contactType` now `?? null`
