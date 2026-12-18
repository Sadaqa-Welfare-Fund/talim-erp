## 1. Move the marker in the domain

- [x] 1.1 `Contact` — add `PrimaryForPartnerId` (nullable `Guid`) with a doc comment saying it names the partner
      this contact is primary for, and that it is only ever equal to `PartnerId` or null
- [x] 1.2 `Contact.LinkToPartner` — clear the marker whenever the partner changes, including on unlink. This is
      the local invariant that replaces the cross-aggregate coordination, and it is the whole reported bug
- [x] 1.2a Capture the **previous** partner id before nulling anything. The cleared-marker event names the partner
      whose activity log gains the row, and that is the partner being left — reading `PartnerId` after the
      assignment yields the new one, or null. Ordering inside the aggregate is the trap here
- [x] 1.3 `Contact` — a method to set and to clear the marker, guarding that it can only be set while linked to
      that same partner. The database enforces it too; the aggregate refuses first, with a business-rule
      violation rather than a driver error
- [x] 1.4 `Contact` — raise the primary-changed event from here, carrying the partner id, the contact id and the
      timestamp. Null contact id when cleared, per the spec. The partner id is the one captured in 1.2a, never
      the post-assignment value
- [x] 1.5 `Partner` — remove `PrimaryContactId`, `SetPrimaryContact` and `PartnerPrimaryContactChangedDomainEvent`
- [x] 1.6 Check whether any rule on `Partner` read `PrimaryContactId`; the design says none does, so confirm
      rather than trust it

## 2. Persistence

- [x] 2.1 `ContactConfiguration` — map `PrimaryForPartnerId` with its own foreign key to `Partners`, alongside the
      existing partner link, with `ON DELETE SET NULL` to match the link beside it. Both actions must clear their
      column for the partner delete in 4.5 to leave a consistent row at commit; a comment should say that, since
      the two behaviours are load-bearing together rather than separately
- [x] 2.2 Do **not** add a `CHECK` here. The rule is the deferred constraint trigger in 2.4a; a `CHECK` looks
      right, is the first thing anyone will reach for, and breaks partner deletion. Leave a comment in
      `ContactConfiguration` saying so, next to the mapping, so the next reader does not add one back
- [x] 2.3 `PartnerConfiguration` — remove the `PrimaryContactId` property mapping, and the comment explaining why
      it had no foreign key, which no longer describes anything
- [x] 2.4 The unique constraint goes in `DEFERRABLE INITIALLY DEFERRED` from the start, via
      `migrationBuilder.Sql`. Do **not** try a plain index first to see whether EF's ordering happens to work:
      statement order within a batch is an implementation detail, so a green run proves nothing about the next
      EF version or the next change set. The argument, not the observation, decides this — see D5
- [x] 2.4a The marker rule is a **deferred constraint trigger**, not a `CHECK`, also via `migrationBuilder.Sql`.
      A `CHECK` cannot be deferred and would be evaluated between the two referential actions a partner delete
      fires, making the delete fail or succeed depending on trigger order — see D2
- [x] 2.5 Generate the migration and read it before trusting it — the drop, the add, and the constraints

## 3. The write surfaces

- [x] 3.1 `SetPartnerPrimaryContactCommandHandler` — clear the partner's current primary, then mark the new one.
      The partner aggregate is no longer written; keep loading it only for the 404 and the response
- [x] 3.2 Keep the ownership rule exactly as it is — adopt an unlinked contact, refuse one belonging to another
      partner, no-op on an unchanged value. It was never about where the marker lived
- [x] 3.2a Short-circuit the no-op **before** clearing. "Clear the current primary, then mark the new one" applied
      literally to the contact that is already primary raises two events and appends two log rows, where the spec
      requires none. Return early when the named contact already holds the marker
- [x] 3.3 `IContactRepository` — a read for the contact currently marked primary for a partner
- [x] 3.4 `UpdateContactCommandHandler` — no new rule needed if 1.2 is right. Confirm that by test rather than by
      reading: this is the handler the bug came through
- [x] 3.5 Check `CreateContactCommandHandler` and `SetContactActive` for anything that assumed the marker lived
      elsewhere

## 4. The read surfaces

- [x] 4.1 `PartnerCatalogueNameResolver` — resolve the primary contact by the marker instead of by
      `Partner.PrimaryContactId`. This costs one query more for a partner with no primary: the pointer could be
      read as absent without asking, the marker cannot
- [x] 4.1a Rewrite `PartnerCatalogueNameResolverContactTests.NoPrimaryContact_IssuesNoContactRead`. It asserts a
      zero-query path that the model removes, so it becomes false rather than failing for a good reason. Replace
      it with one asserting a single lookup regardless, and say in the test why the old guarantee went
- [x] 4.2 Confirm `ResolveForListAsync` is still untouched — the partner list does not carry the primary contact
      and must not start querying for it
- [x] 4.3 Confirm both database rules exist in the built database, not merely in the migration file — the
      constraint trigger and the deferred unique constraint. EF does not know about either, so nothing else will
      notice if the migration's raw SQL silently did not run
- [x] 4.4 Confirm a local database rebuilt from scratch comes up clean, since existing rows in the broken state
      would be rejected by the new constraint
- [x] 4.5 Prove the partner delete, by raw SQL against the real database rather than through an endpoint — there
      is none, and the point is that the schema is right before one arrives. `DELETE FROM "Partners"` for a
      partner one of whose contacts is marked primary: expect success, the contact surviving with both columns
      null. If this fails, the rule is not deferred and D2 was not implemented as written

## 5. Events and logs

- [x] 5.1 The contact's event handler writes the **partner's** activity row with action `PrimaryContactChanged`,
      and the contact's own row
- [x] 5.1a One decision, one partner row. A switch clears one contact and marks another, so it raises two marker
      events; the partner's log takes one row for it, naming the incoming contact. `ClearPrimaryMarker` takes an
      optional `supersededBy`, the event carries it as `SupersededByContactId`, and the handler skips the partner
      row when it is set. Not cosmetic: both events carry the command's single `nowUtc`, so two rows are
      indistinguishable by timestamp and the log cannot say which is current — see D4a
- [x] 5.1b A clear with no successor keeps its own partner row — the request naming no contact, and a contact
      leaving its partner. The guard is on the handover, not on clearing
- [x] 5.2 Remove the partner-side handler for the deleted event
- [x] 5.3 Confirm both rows commit atomically with the change, through the transaction behavior, as every other
      log row does

## 6. Prove it

- [x] 6.1 The reported scenario, as a test: a contact that is its partner's primary is unlinked; assert it is no
      longer primary and the partner has none
- [x] 6.2 The worse variant: the same contact moved to a **different** partner; assert it arrives unmarked and the
      first partner has no primary
- [x] 6.3 The database-level proof: attempt to write the inconsistent state directly, bypassing the aggregate,
      and assert the write is refused. Without this the change only proves the aggregate behaves — the point is
      that nothing else can misbehave either
- [x] 6.3a Assert **which** rule refused, not that something threw. Every negative checks the SQL state
      (`23514` trigger, `23505` unique), and the helper catches only `PostgresException` so a dead container
      fails the test instead of reading as a successful rejection. The constraint name is asserted for the
      unique constraint only — the trigger's `RAISE` carries no `CONSTRAINT`, and adding one would mean editing
      the migration, which this change leaves alone. See D2a
- [x] 6.4 Two primaries for one partner: refused
- [x] 6.5 Many unmarked and unlinked contacts coexist without colliding — the null-tolerance the uniqueness relies
      on
- [x] 6.6 The endpoint's existing behaviour is unchanged: adopt, refuse a foreign contact, refuse a missing one,
      clear, no-op. These tests exist; they must pass with minimal edits, and any edit beyond renaming is a
      signal the contract moved when it should not have
- [x] 6.6a The no-op specifically, at the log level: setting the primary to the contact that already holds it
      appends **no** activity row. Asserting the returned state is not enough — 3.2a is about events, and a
      clear-then-mark implementation returns the correct state while writing two rows
- [x] 6.6b `ContactType.Primary` and the marker are independent: a partner whose marked contact is typed
      something else, and a contact typed `Primary` that is nobody's marker, are both valid
- [x] 6.6c The switch at the log level: a partner whose primary is A has it set to B, and **exactly one**
      `PrimaryContactChanged` row exists for the partner, naming B — while both contacts keep their own rows.
      Companion cases: a superseded clear writes no partner row, a standalone clear still writes one. The command
      handler and the event handler are both real, with only the repositories mocked; the dispatch interceptor
      belongs to the `DbContext`, so the unit test drains the registered events itself
- [x] 6.7 Verify the new tests fail without the change — remove the clearing in `LinkToPartner`, watch 6.1 go
      red; drop the constraint trigger, watch 6.3 go red; restore. Both halves of the guarantee have to be seen
      failing separately, or one could be carrying the other
- [x] 6.8 `dotnet build` and the full test suite
- [x] 6.9 `openspec validate move-primary-contact-marker-to-contact --strict`

## 7. Close the loop

- [x] 7.1 Redo the analysis for `accept-primary-contact-on-partner-create` on this model before writing it — the
      ownership rule now lives on the contact, so where the create-time check belongs needed deciding again. Done: the analysis is in accept-primary-contact-on-partner-create, formalised and left unscheduled
- [ ] 7.2 Reconsider `translate-persistence-constraint-violations`, parked awaiting a trigger. A
      database-enforced invariant whose violation currently returns a 500 is that trigger. It inherits one
      open item from 6.3a: the trigger raises no `CONSTRAINT`, so keying a domain error off the constraint name
      needs that option added to the migration first — see D2a
- [x] 7.3 Run `/opsx:archive move-primary-contact-marker-to-contact`
