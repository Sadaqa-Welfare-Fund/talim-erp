## Why

> I want to create a partner with the least possible. Partner name, type and e-mail required only. Everything
> else optional.

> When creating, we must be able to check whether a partner with that name already exists. If it does, we do
> not let it be created. Do not distinguish upper from lower case.

A partner could always be recorded with an address, but not without one, and the same went for a phone number.
Both are things nobody has to hand at the moment an organisation is first entered — they arrive from the
organisation later, or not at all. A form that demands an address before it will record a name is asking for a
fabrication, which is the same failure the contacts module named when it made its own fields optional.

And nothing stopped two partners being called the same thing: not the API, not the database. The list, the
activity feed and every reference chip then name two different organisations identically, and no reader can
tell them apart.

## What Changes

- **A partner requires a name, a type and an email.** The phone, the website, the address, the operating
  countries, the served program areas, the recommendation summary, the red flags and the bank accounts are all
  optional.
- **The address is optional and partial.** Line 1 and the country are its anchor; the **city is optional**. A
  city still requires its country, and the reverse is fine — the same rule the contacts module states.
- **Three columns become nullable**: `Phone`, `AddressLine1`, `AddressCityId`. `AddressCountryId` becomes
  nullable too, because the owned type as a whole is optional. `AddressLine2`, `AddressState` and
  `AddressPostalCode` were already nullable.
- **`Partners.AddressCityId` loses a stale `DEFAULT`.** It was given one when the column was added as NOT NULL
  to a populated table, and making the column nullable does not remove it. It is harmless while every row
  carries an address and breaks the first insert that does not.
- **The partner name becomes unique, case-insensitively**, enforced by a unique index on a stored computed
  `NormalizedName` column — the pattern eleven catalogue configurations already use.
- **The check runs on create and on rename.** The index cannot tell one from the other, so a check that existed
  only on create would leave the name unguarded from the first edit onward.
- **The due-diligence control leaves the create form.** The create endpoint never accepted the field, so the
  value was being discarded in silence and the partner was born `NotStarted` regardless. The control already
  contradicted the frontend's own `partner-create` requirement.
- **A duplicate name is reported on the name field**, not only in a toast: the create form now maps the
  server's field-indexed error dictionary onto the controls it owns.
