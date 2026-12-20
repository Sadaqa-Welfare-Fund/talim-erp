import { describe, expect, it } from 'vitest'
import type { TaskOwnerKind } from '~~/layers/tasks/constants/task-owner'

/**
 * The modal's owner mapping, mirrored from `TaskCreateModal.buildPayload`. Both
 * modes collapse to one `{ kind, id }` before this runs, so one function covers
 * the locked panels and the open list dialog alike.
 */
function ownerFields(owner: { kind: TaskOwnerKind | null, id: string | null }) {
  return {
    partnerId: owner.kind === 'partner' ? owner.id : null,
    campaignId: owner.kind === 'campaign' ? owner.id : null,
    projectId: owner.kind === 'project' ? owner.id : null,
    contactId: owner.kind === 'contact' ? owner.id : null,
  }
}

const KINDS: { kind: TaskOwnerKind, field: string }[] = [
  { kind: 'partner', field: 'partnerId' },
  { kind: 'campaign', field: 'campaignId' },
  { kind: 'project', field: 'projectId' },
  { kind: 'contact', field: 'contactId' },
]

describe('the owner mapping', () => {
  it.each(KINDS)('sends $kind in $field and nulls the rest', ({ kind, field }) => {
    const o = ownerFields({ kind, id: 'x1' }) as Record<string, string | null>
    expect(o[field]).toBe('x1')
    const set = Object.entries(o).filter(([, v]) => v !== null).map(([k]) => k)
    expect(set).toEqual([field])
  })

  it('never sends two owners, for any kind', () => {
    for (const { kind } of KINDS) {
      const o = ownerFields({ kind, id: 'x1' })
      expect(Object.values(o).filter(Boolean)).toHaveLength(1)
    }
  })
})

/**
 * `TaskOwnerPicker` clears the record whenever the kind changes. Mirrored here
 * because it is the regression the component exists to prevent: without it, the
 * previous id survives into the new kind's field and the server rejects with an
 * error naming a field the caller never touched.
 */
function changeKind(
  state: { kind: TaskOwnerKind | null, id: string | undefined },
  next: TaskOwnerKind | null,
) {
  return next === state.kind ? state : { kind: next, id: undefined }
}

describe('changing the owner kind', () => {
  it('clears a record already chosen', () => {
    const after = changeKind({ kind: 'partner', id: 'acme' }, 'project')
    expect(after).toEqual({ kind: 'project', id: undefined })
  })

  it('never lets one kind’s id reach another kind’s field', () => {
    const after = changeKind({ kind: 'partner', id: 'acme' }, 'project')
    const o = ownerFields({ kind: after.kind, id: after.id ?? null })
    expect(o.projectId).toBeNull()
    expect(o.partnerId).toBeNull()
  })

  it('leaves the record alone when the kind is re-selected', () => {
    const state = { kind: 'partner' as TaskOwnerKind, id: 'acme' }
    expect(changeKind(state, 'partner')).toBe(state)
  })
})

/**
 * Open mode requires BOTH halves. The API accepts a task with no owner; the UI
 * deliberately does not offer that, so no surface in the app produces one.
 */
function ownerErrors(kind: TaskOwnerKind | null, id: string | undefined) {
  const e: Record<string, string> = {}
  if (!kind) e.ownerKind = 'Choose what this task belongs to'
  else if (!id) e.ownerId = 'Choose a record'
  return e
}

describe('open-mode owner validation', () => {
  it('requires a kind', () => {
    expect(ownerErrors(null, undefined)).toHaveProperty('ownerKind')
  })

  it('requires a record once a kind is chosen', () => {
    const e = ownerErrors('project', undefined)
    expect(e).toHaveProperty('ownerId')
    expect(e).not.toHaveProperty('ownerKind')
  })

  it('passes with both', () => {
    expect(ownerErrors('project', 'p1')).toEqual({})
  })

  it('offers no way to submit without an owner', () => {
    // There is no "not linked" option: an unowned task surfaces only in /tasks,
    // never in the context where someone would look for it.
    expect(Object.keys(ownerErrors(null, undefined))).toHaveLength(1)
  })
})
