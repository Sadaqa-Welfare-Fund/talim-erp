## Why

> Please add the option to include multiple contacts for each partner.

A partner could always hold many contacts, so the request is not about the relationship. It is about the cost
of adding them. A contact required eight fields — name, contact type, email, phone, country, city, preferred
channel — and four of those are things nobody has to hand when a partner names the four people who run their
programmes.

The result was that contacts got entered later, or not at all, or entered with guessed values. A form that
demands a preferred communication channel before it will record a phone number is asking for a fabrication.

## What Changes

- **A contact requires a name, an email and a phone number.** Contact type, preferred channel, country and city
  become optional; job title and languages stay optional as they were.
- **Four columns become nullable**: `ContactType`, `PreferredChannel`, `CountryId`, `CityId`.
- **A city still requires its country.** The reverse is fine — a country with no city is a legitimate partial
  address.
- **`POST /api/contacts` takes a list.** The single case is a batch of one. All or nothing, at most 50 per
  submission, errors addressed to the entry that caused them.
- **Contact statistics gain an `Unspecified` bucket** on each newly-optional axis.
- **On a full-replace update, an omitted preferred channel now clears it** rather than being rejected.

**Decisions taken here, stated so they can be overridden rather than discovered:**

- **The endpoint's body is replaced rather than a `/batch` route added.** A second route means a second
  validator and a second handler that must agree with the first, and that duplication is what has repeatedly
  bitten this module — the create modal already carried its own drifted copy of the page form's validation. One
  route means the city-requires-country rule exists once. The route had exactly one consumer, so migration cost
  one place.
- **All or nothing.** A partial success forces the client to reconcile what exists against what it sent. The
  form keeps the user's input, so fixing the named row and resubmitting is cheap.
- **`PartnerId` stays per item**, not on the envelope. The route is `/api/contacts`, not partner-scoped, and
  the page form creates contacts that may have no partner at all. Per item makes the batch of one literally the
  previous payload wrapped in an array.
- **A batch carries at most 50 contacts.** Justified on its own rather than by precedent: the sibling ratings
  batch has no cap and does not need one, because a partner type has a finite criteria set and each may appear
  once. Nothing bounds a contact batch, and an uncapped list on an authenticated but unprivileged route is a
  denial-of-service shape.
- **A repeated email within one submission is rejected**, naming both positions. This introduces no uniqueness
  constraint on contact email; it constrains one payload, where the same person appearing twice is a typing
  error rather than an intent.
- **An omitted preferred channel clears it.** See the design — this reverses a requirement whose stated reason
  was precisely this failure mode, and it is the decision in this change most likely to be argued with.
