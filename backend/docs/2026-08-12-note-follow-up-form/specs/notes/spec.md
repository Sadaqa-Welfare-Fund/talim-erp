# notes Specification (delta)

## ADDED Requirements

### Requirement: A note can be marked as an incident

The create modal SHALL offer a control marking the note as describing something that went wrong, off by default,
and SHALL send it with the write.

It SHALL gate nothing. It opens no fields, blocks no submit, and is not required by anything — the note behaves
identically with it on or off. Its one further effect is on the follow-up's suggested priority, below.

The feed entry SHALL show an incident badge **beside the note's timestamp**, on the author line where a reader
scanning a feed is already looking. It SHALL be a badge rather than a treatment of the whole row: a feed where
some rows shout is harder to read than one where they do not, and the badge shares its line with the owner chip
and the retract control.

The app SHALL NOT filter or count notes by this flag. The API exposes no such parameter, and offering a control
that silently narrowed nothing would be worse than offering none.

#### Scenario: Writing a note marked as an incident

- **WHEN** the caller ticks the incident control and submits
- **THEN** the note is written recorded as an incident

#### Scenario: The flag is off by default

- **WHEN** the modal opens
- **THEN** the incident control is not ticked

#### Scenario: An incident reads at a glance in the feed

- **WHEN** a note recorded as an incident renders
- **THEN** a badge appears beside its timestamp

#### Scenario: An ordinary note carries no badge

- **WHEN** a note not recorded as an incident renders
- **THEN** no incident badge appears

### Requirement: Requiring a follow-up opens task fields in the same modal

The create modal SHALL offer a control requesting a follow-up, off by default. Ticking it SHALL reveal the
fields a task needs **in the dialog already open**, and SHALL NOT open a second dialog or navigate away.

The fields SHALL be exactly what the API requires and nothing more:

| Field | Behaviour |
|---|---|
| title | asked, required |
| task type | asked, required, from the task type catalogue |
| due | asked, required, **date and time** |
| priority | prefilled and editable |
| assignee | prefilled with the caller, editable |

The modal SHALL NOT ask for an owner, a description or tags. The owner is copied from the note by the server;
the note **is** the description; tags belong to the task surface.

The due control SHALL capture a **time as well as a date**. A date-only value serialises to midnight, which east
of UTC has already passed for most of the working day — a follow-up entered as due today would arrive overdue.

Submitting SHALL write the note and its task as one request. A note whose follow-up is refused SHALL leave the
dialog open with **everything** the caller typed, the body included.

#### Scenario: Requesting a follow-up

- **WHEN** the caller ticks the follow-up control
- **THEN** the task fields appear within the same dialog

#### Scenario: The follow-up is written with the note

- **WHEN** the caller completes the body and the follow-up fields and submits
- **THEN** one request is issued, and both the note and its task are created

#### Scenario: An unrequested follow-up sends nothing

- **WHEN** the caller submits without ticking the follow-up control
- **THEN** the request carries no follow-up and no task is created

#### Scenario: Untouched fields do not reach the request

- **WHEN** the caller ticks the follow-up control, then unticks it, and submits
- **THEN** the request carries no follow-up

#### Scenario: A refused follow-up preserves the whole draft

- **WHEN** the server refuses the write
- **THEN** the dialog stays open with the body and every follow-up field intact

#### Scenario: The due control captures a time

- **WHEN** the caller sets a due date
- **THEN** a time is captured with it rather than defaulting to the start of the day

### Requirement: The follow-up's priority is suggested, never imposed

The priority field SHALL be prefilled — the raised value when the note is marked as an incident, the API's own
default otherwise — and SHALL remain editable.

The suggestion SHALL stop applying **once the caller has chosen a priority themselves**. Toggling the incident
control after that SHALL NOT move the field. A prefill that overwrote a deliberate choice would make an editable
control a lie about what will be recorded.

The server SHALL NOT be relied on to derive priority from the incident flag, and does not: whatever the field
shows is what is sent and what is recorded.

#### Scenario: Marking an incident raises the suggested priority

- **WHEN** the caller ticks the incident control with the priority field untouched
- **THEN** the field moves to the raised value

#### Scenario: A chosen priority survives the incident control

- **WHEN** the caller chooses a priority and then ticks the incident control
- **THEN** the field keeps the caller's choice

#### Scenario: A chosen priority survives unticking too

- **WHEN** the caller chooses a priority and then unticks the incident control
- **THEN** the field keeps the caller's choice

#### Scenario: What is shown is what is sent

- **WHEN** a note marked as an incident is submitted with a low priority chosen
- **THEN** the request carries the low priority

### Requirement: A note about a task cannot request a follow-up

The follow-up control SHALL be unavailable while the note's owner is a **task**, with the reason stated rather
than left to be inferred.

A note attaches to five owner kinds and a task to four — a task cannot own a task — so there is no owner to pass
on. The server refuses this combination; the control mirrors that refusal so the caller meets it before
submitting, **not** so that the rule is enforced here. The rule is the server's.

Where the owner is fixed by the surface that opened the modal, the control SHALL be unavailable from the moment
it opens. Where the owner is chosen in the modal, the control SHALL follow that choice as it changes.

When a caller who has already filled the follow-up then chooses a task as the owner, the app SHALL **keep what
they typed**, collapse the section with the reason shown, omit the follow-up from the request, and **restore the
fields** if another owner kind is chosen. Discarding them would be silent data loss caused by a choice made
elsewhere in the same form; refusing the owner change would let a secondary section veto the primary decision.

#### Scenario: A note panel on a task offers no follow-up

- **WHEN** the modal opens with a task as its fixed owner
- **THEN** the follow-up control is unavailable and states why

#### Scenario: Choosing a task withdraws the follow-up

- **WHEN** the caller picks a task as the owner in the modal
- **THEN** the follow-up section collapses with the reason shown

#### Scenario: The typed follow-up survives the detour

- **WHEN** the caller fills the follow-up, picks a task as the owner, then picks a partner
- **THEN** the follow-up section reopens with every field as they left it

#### Scenario: A collapsed follow-up is not sent

- **WHEN** the caller fills the follow-up, picks a task as the owner, and submits
- **THEN** the request carries no follow-up and the note is written against that task

#### Scenario: Notes about other records are unaffected

- **WHEN** the modal's owner is a partner, campaign, project or contact
- **THEN** the follow-up control is available

### Requirement: A follow-up needs a task type, and its absence blocks only the follow-up

The follow-up control SHALL be unavailable when no task types are configured, stating that one is required —
the same message the task create surface shows for the same catalogue.

The note SHALL remain writable. This differs from the task create surface deliberately: there an empty catalogue
blocks the whole dialog, because a task cannot exist without a type. Here the note can, and blocking it would
make a missing catalogue entry cost the caller the thing they came to write.

#### Scenario: No task types configured

- **WHEN** the modal opens and the task type catalogue is empty
- **THEN** the follow-up control is unavailable and says a task type is required

#### Scenario: The note still writes

- **WHEN** the task type catalogue is empty and the caller submits a body
- **THEN** the note is written

### Requirement: The feed reports a note's follow-up, including when it is gone

A feed entry SHALL show the task a note caused, carrying the task's **status** rather than its identifier alone —
a reader asking whether a note was followed up is asking whether the follow-up is still outstanding, which an
identifier and a title cannot answer.

The follow-up SHALL link to the task **only for a caller who can read tasks**. Without that grant it SHALL still
render, with its status, and simply not navigate — a reader may legitimately learn that a note was followed up
without being entitled to open the task. This is the rule the interaction feed already applies to its subjects.

A note reporting that a follow-up was **required** with no task to show for it SHALL render as exactly that: the
requirement, with no status and no link. It SHALL NOT be rendered as a note that required nothing. The flag is
what the note recorded when it was written and the reference is what exists now; the API states that the two are
not derivable from each other.

#### Scenario: A note with a live follow-up

- **WHEN** a note whose follow-up task exists renders for a caller who can read tasks
- **THEN** the entry shows the task's status and links to it

#### Scenario: Without task read access

- **WHEN** the same note renders for a caller who cannot read tasks
- **THEN** the entry still shows the follow-up and its status, and does not link

#### Scenario: A required follow-up with nothing to show

- **WHEN** a note reports that a follow-up was required and carries no follow-up task
- **THEN** the entry says a follow-up was required, with no status and no link

#### Scenario: A note that needed nothing

- **WHEN** a note reports no follow-up requirement
- **THEN** the entry shows nothing about follow-ups

## MODIFIED Requirements

### Requirement: Writing a note opens a modal born linked to the record

The panel SHALL carry a header row showing the note count and a create trigger, and the trigger SHALL open a modal dialog that writes a note already attached to the record the panel is showing. The owner SHALL be locked: named in a read-only banner rather than chosen, and forced into the payload.

A modal rather than an inline composer. Every other create surface in the app is a dialog, and the panel's header row matches the task panels sitting beside it in the same tab strips. The banner also states what the note will attach to, which a bare textarea cannot — and on a page of tabs, what a note is about is exactly the thing a writer can lose track of.

The modal SHALL enforce the body limit the API enforces, SHALL NOT submit an empty or whitespace-only body, and SHALL keep its draft when the server refuses — retyping prose is the worst thing a failed request can cost.

A successful write SHALL reload the feed rather than splice the new note in locally. The feed is ordered newest-first, so a reload puts the note where it belongs and keeps the total and the paginator honest.

The modal SHALL use **two validation styles**, each matched to what it guards. The body SHALL keep the submit
control **disabled** while it is empty: an empty textarea explains its own disabled button. The follow-up fields
SHALL instead leave the control **enabled** and report per-field errors on submit, moving the caller to the
first offending field — four blank fields do not explain a dead button, and a control that refuses without
saying why is the worst of the options. This is the pattern the task create surface already uses for these same
fields.

The create control SHALL NOT be gated on task permissions even though a follow-up creates a task. The endpoint
requires only the note write permission, so hiding the control would assert a rule the server does not enforce —
the mistake the task-owner refusal avoids by living on the server rather than in a disabled control.

#### Scenario: Writing a note

- **WHEN** the caller opens the modal, types a body and submits
- **THEN** a note is created against the panel's owner
- **AND** the dialog closes and the feed reloads so the new note appears at its top

#### Scenario: The owner is named, not chosen

- **WHEN** the modal opens
- **THEN** it names the record the note will attach to and offers no way to change it

#### Scenario: Empty body

- **WHEN** the body is empty or only whitespace
- **THEN** the submit control does not act and no request is issued

#### Scenario: An incomplete follow-up reports which field

- **WHEN** the caller requests a follow-up, leaves a required field blank and submits
- **THEN** the submit is allowed to act, no request is issued, and the offending field is named and brought into view

#### Scenario: Over-long body

- **WHEN** the body would exceed the API's limit
- **THEN** the modal prevents it rather than letting the server reject it

#### Scenario: Failure preserves the draft

- **WHEN** the server refuses the write
- **THEN** the dialog stays open with the body intact

#### Scenario: Reopening starts clean

- **WHEN** the caller closes the dialog and opens it again
- **THEN** the body is empty, the two flags are off, and the follow-up fields are blank

#### Scenario: Trigger hidden without permission

- **WHEN** a caller holds only `srm:notes.read`
- **THEN** the feed renders and no create trigger is offered

#### Scenario: The follow-up is offered without task permissions

- **WHEN** a caller holds `srm:notes.manage` and no task permission
- **THEN** the follow-up control is offered, matching what the endpoint accepts
