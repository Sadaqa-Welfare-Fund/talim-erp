## Context

Contact and Partner both persist contactable details through value objects, and both bound them only
at the column:

```
Application  Create/UpdateXCommandValidator   Must(EmailAddress.TryCreate)   ← format only
SharedKernel EmailAddress / PhoneNumber       regex, unbounded length
Infrastructure  ContactConfiguration          HasMaxLength(256) / (64)
Postgres     varchar(256) / varchar(64)       22001 when exceeded
```

Both regexes admit arbitrary length: `EmailAddress` matches `^[^@\s]+@[^@\s]+\.[^@\s]+$`, and
`PhoneNumber`'s `^[+]*[(]{0,1}[0-9]{1,4}[)]{0,1}[-\s\./0-9]*$` ends in an unbounded character class.
The Partner address fields have no value object at all — plain strings straight to `varchar(200)`.

Measured gap, all of it in Contact and Partner:

| Aggregate | Column | Cap | Create validator | Update validator |
|---|---|---|---|---|
| Contact | Email | 256 | missing | missing |
| Contact | Phone | 64 | missing | missing |
| Contact | Whatsapp | 64 | missing | missing |
| Contact | EmergencyContact | 64 | missing | missing |
| Partner | Email | 256 | missing | missing |
| Partner | Phone | 64 | missing | missing |
| Partner | Website | 300 | missing | missing |
| Partner | AddressLine1 | 200 | missing | missing |
| Partner | AddressLine2 | 200 | missing | missing |
| Partner | AddressCity | 120 | missing | missing |
| Partner | AddressState | 120 | missing | missing |
| Partner | AddressPostalCode | 30 | missing | missing |

Campaign and Project were checked against their configurations and are complete — every capped column
there already has a matching `MaximumLength`. Contact's `Name`/`JobTitle`/`City` are also already
covered, which is what made the omission on the sibling fields easy to miss.

## Goals / Non-Goals

**Goals:**

- An over-length contactable value is a 400 naming the field, not a 500 from the driver.
- A value object cannot exist holding a value the system cannot persist.
- The bound is declared once per value, and the mapping follows from the declaration.

**Non-Goals:**

- Bounding `AdditionalEmails`/`AdditionalPhones`. They serialise to `jsonb`, so there is no column to
  overflow and no crash to fix. They do accept unbounded input, which is worth deciding on, but the
  decision is "what should the limit be" rather than "restore the limit that exists".
- A global exception handler. Its absence is why this class of mistake reaches the client as a bare
  500 rather than a handled response; already tracked as a follow-up.
- Revisiting the numbers themselves. See the decision below.

## Decisions

**Length moves into the value object, not just the validator.**
The review asked for `.MaximumLength()` on the validator. That closes the HTTP path, which is where
the reported failure comes from, but `EmailAddress.Create` remains able to return an instance holding
an unstorable value, and the mappers call it directly (`ContactMappers.cs:121`,
`PartnerMappers.cs:89`). A value object whose invariant is "this is a valid email address" while
holding ten thousand characters is not enforcing its invariant. Format and length are the same kind of
claim about the value.

**Keep the explicit `MaximumLength` in the validators anyway.**
Once `TryCreate` enforces the bound, the `Must(...)` rule would already reject an over-length value —
but with the message `"Invalid email address format."`, which sends the submitter looking for a typo
in a value that is perfectly well formed. The explicit rule is about the message, not the check.

**Keep 256 and 64 rather than choosing better numbers.**
RFC 5321 caps an email address at 254, so the 256 column is two characters more permissive than the
standard — it rejects nothing valid. Changing it to 254 would be more correct and would require a
migration in a change whose entire point is that nothing about storage moves. Same for 64 on phone,
which is generous for E.164 but harmless. If the numbers should change, that is a separate decision
with a separate migration.

**The address bounds go on `Address`, not on `Partner`.**
The address fields turned out to be an `Address` value object in `SharedKernel`, beside `EmailAddress`
and `PhoneNumber` — the configuration maps them through `OwnsOne`, which is what made them look like
loose columns. So they fall under the same rule as the other two: the bound is declared on the type
and enforced at construction. `Address.Create` today guards only `NullOrWhiteSpace` on line 1 and city,
so it has the same hole for the same reason.

It keeps its throwing-only shape rather than gaining a `TryCreate` to match the other two. Adding a
second construction idiom is a refactor of its own, and the partner validators do not currently call
`Address.Create` at all — they check the fields individually, which is where the `MaximumLength` rules
land.

**A constant on the aggregate for `Website`.**
`Website` is a plain string property with no type of its own, so it follows what
`align-catalogue-name-lengths` established for catalogue names and what the activity logs did before
that: a constant on the aggregate, read by the configuration and the validator.

**Delete `ValidationExtensions` rather than adopt it.**
It looks like the natural home for this rule, but it has no call sites anywhere in the repo, and it
implements the check by catching an exception from `Create` — the pattern `TryCreate`'s own doc comment
was written to replace. Keeping an uncalled second copy of a rule that is about to gain a new clause
is how the two copies end up disagreeing.

## Risks / Trade-offs

- **`SharedKernel` is shared with Identity and Notifications, and `TryCreate` becomes stricter** → The
  change is breaking for any caller holding an over-length value. A repo-wide search finds only the
  SRM validators, mappers and EF conversions, all of which already handle rejection. Task 5.2 greps
  the other services rather than trusting this paragraph.
- **An existing row is longer than the new bound and fails to materialise on read** → It cannot be: the
  columns have always been `varchar(256)`/`varchar(64)`, so no stored value exceeds the constant the
  value object will now enforce. The EF conversion calls `Create` on read, which is exactly the path
  that would break if this were wrong.
- **Nothing that used to work starts failing** → The rejected range was never storable. Every request
  in it currently ends in a 500 having written nothing.
- **Twenty-four near-identical rules invite a wrong constant on one field** → The boundary tests in
  task 4 assert per field rather than per aggregate, so a field pointed at the wrong constant fails
  rather than looking plausible.
- **The value objects gain a bound but a third aggregate later maps them at a different length** →
  Task 3.3 has the configurations read the constant, so a future mapping that wants a different number
  has to say so explicitly rather than drift.

## Migration Plan

None. Every constant equals the value its column already carries. Verified by task 5.1, not assumed.

## Open Questions

- Should `AdditionalEmails`/`AdditionalPhones` carry a bound, and per element or per collection? They
  are `jsonb`, so nothing forces an answer, which is why they are out of scope here rather than
  guessed at.
- The 256-vs-254 mismatch with RFC 5321 is real but harmless. Worth folding into whichever change next
  touches the contact columns for another reason.
