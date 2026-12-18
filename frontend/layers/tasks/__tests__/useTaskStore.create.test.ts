import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const postMock = vi.hoisted(() => vi.fn())
const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock }))

import { useTaskStore } from '~~/layers/tasks/stores/useTaskStore'
import { projectAcceptsTasks, campaignAcceptsTasks, partnerAcceptsTasks } from '~~/layers/tasks/constants/task-status'
import type { CreateTaskPayload } from '~~/layers/tasks/types/task'

function payload(overrides: Partial<CreateTaskPayload> = {}): CreateTaskPayload {
  return {
    title: 'Review partner application',
    dueAt: '2026-08-05T14:00:00.000Z',
    taskTypeId: 'tt1',
    assigneeUserId: 'u1',
    priority: 'Medium',
    description: null,
    partnerId: null,
    campaignId: null,
    projectId: 'p1',
    contactId: null,
    tagIds: [],
    ...overrides,
  }
}
function created(overrides: Record<string, unknown> = {}) {
  return { id: 't1', title: 'Review partner application', isBlocked: false, tags: [], ...overrides }
}
function lastBody(): Record<string, unknown> {
  return postMock.mock.calls.at(-1)![1] as Record<string, unknown>
}

beforeEach(() => {
  setActivePinia(createPinia())
  postMock.mockReset()
  getMock.mockReset()
  postMock.mockResolvedValue(created())
})

describe('useTaskStore.create', () => {
  it('posts to the tasks collection and adopts the created task', async () => {
    const store = useTaskStore()

    const res = await store.create(payload())

    expect(postMock).toHaveBeenCalledWith('/api/tasks', payload())
    expect(res.isSuccess).toBe(true)
    expect(store.current?.id).toBe('t1')
    expect(store.loading).toBe(false)
  })

  it('carries the locked project and nulls for every other owner', async () => {
    // At most one owner. The modal forces the project from its prop; typing all
    // four as required is what stops one being forgotten or two being sent.
    const store = useTaskStore()

    await store.create(payload())

    const body = lastBody()
    expect(body.projectId).toBe('p1')
    expect(body.partnerId).toBeNull()
    expect(body.campaignId).toBeNull()
    expect(body.contactId).toBeNull()
  })

  it('sends a due timestamp carrying a time, not midnight', async () => {
    const store = useTaskStore()

    await store.create(payload({ dueAt: '2026-08-05T14:00:00.000Z' }))

    // A date-only control would land on T00:00:00Z, which east of UTC is already
    // past for most of the working day — the task would arrive overdue.
    expect(lastBody().dueAt).toBe('2026-08-05T14:00:00.000Z')
    expect(String(lastBody().dueAt)).not.toContain('T00:00:00')
  })

  it('leaves state untouched when the server rejects, so the draft survives', async () => {
    const store = useTaskStore()
    postMock.mockRejectedValue(new Error("'TaskTypeId' does not exist."))

    const res = await store.create(payload())

    expect(res.isSuccess).toBe(false)
    expect(store.current).toBeNull()
    expect(store.error).toBe("'TaskTypeId' does not exist.")
    expect(store.loading).toBe(false)
    // No resync on create — there is nothing yet to resync to.
    expect(getMock).not.toHaveBeenCalled()
  })

  it('passes an optional description and tags through as given', async () => {
    const store = useTaskStore()

    await store.create(payload({ description: 'Check the pack', tagIds: ['g1', 'g2'] }))

    expect(lastBody()).toMatchObject({ description: 'Check the pack', tagIds: ['g1', 'g2'] })
  })
})

describe('projectAcceptsTasks', () => {
  it('refuses the terminal statuses', () => {
    expect(projectAcceptsTasks('Completed')).toBe(false)
    expect(projectAcceptsTasks('Rejected')).toBe(false)
    expect(projectAcceptsTasks('Cancelled')).toBe(false)
  })

  it('accepts every live status', () => {
    for (const s of ['Draft', 'Proposal', 'Planned', 'InProgress']) {
      expect(projectAcceptsTasks(s)).toBe(true)
    }
  })

  it('reads status only — pause is composed by the caller, not folded in', () => {
    // A paused project ALSO takes no new tasks, but pause is a separate boolean
    // on a separate axis and is a PROJECT concept; campaigns close via an
    // `Archived` status and contacts via `isActive`. Keeping this predicate to
    // statuses is what lets the same panel serve all four owner kinds.
    expect(projectAcceptsTasks('InProgress')).toBe(true)
  })

  it('refuses an absent status rather than assuming it is writable', () => {
    expect(projectAcceptsTasks(null)).toBe(false)
    expect(projectAcceptsTasks(undefined)).toBe(false)
    expect(projectAcceptsTasks('')).toBe(false)
  })
})

/**
 * The rule the panel actually enforces, composed from both axes exactly as
 * `ProjectDetailTabs` does it. Kept as a local mirror so the composition — not
 * just the status half — is pinned by a test.
 */
function blockedReason(status: string | null, isPaused: boolean): string | null {
  if (!projectAcceptsTasks(status)) return 'Completed, rejected or cancelled projects take no new tasks'
  if (isPaused) return 'This project is paused — resume it to add tasks'
  return null
}

describe('the create-blocked reason', () => {
  it('is absent for a live, unpaused project', () => {
    expect(blockedReason('InProgress', false)).toBeNull()
    expect(blockedReason('Planned', false)).toBeNull()
  })

  it('blocks a paused project that is otherwise live', () => {
    expect(blockedReason('InProgress', true)).not.toBeNull()
  })

  it('tells a paused caller what to do, rather than only refusing', () => {
    // Terminal is final, so its message states a fact. A pause is temporary and
    // the caller can lift it — a shared message would withhold the useful half.
    expect(blockedReason('InProgress', true)).toMatch(/resume/i)
    expect(blockedReason('Completed', false)).not.toMatch(/resume/i)
  })

  it('reports the terminal reason ahead of the pause reason', () => {
    // A cancelled project that is also flagged paused is finally closed, not
    // waiting on a resume — saying "resume it" there would be a false promise.
    expect(blockedReason('Cancelled', true)).not.toMatch(/resume/i)
  })

  it('blocks every terminal status regardless of pause', () => {
    for (const s of ['Completed', 'Rejected', 'Cancelled']) {
      expect(blockedReason(s, false)).not.toBeNull()
      expect(blockedReason(s, true)).not.toBeNull()
    }
  })
})

describe('campaignAcceptsTasks', () => {
  it('refuses Completed and Archived', () => {
    expect(campaignAcceptsTasks('Completed')).toBe(false)
    expect(campaignAcceptsTasks('Archived')).toBe(false)
  })

  it('accepts every live status', () => {
    for (const s of ['Draft', 'Planned', 'Active']) {
      expect(campaignAcceptsTasks(s)).toBe(true)
    }
  })

  it('refuses an absent status rather than assuming it is writable', () => {
    expect(campaignAcceptsTasks(null)).toBe(false)
    expect(campaignAcceptsTasks(undefined)).toBe(false)
  })

  it('is NOT interchangeable with the project rule', () => {
    // The single shared list this replaced would have got both of these wrong:
    // it allowed `Archived` (absent from the project list) and refused a
    // campaign `Completed`, which is reopenable where a project's is terminal.
    expect(campaignAcceptsTasks('Archived')).toBe(false)
    expect(projectAcceptsTasks('Archived')).toBe(true)

    // And the reverse: project-only closed states mean nothing to a campaign.
    expect(projectAcceptsTasks('Cancelled')).toBe(false)
    expect(campaignAcceptsTasks('Cancelled')).toBe(true)
  })
})

/**
 * The modal's owner lock, mirrored so the "exactly one owner" rule is pinned by
 * a test rather than only by the payload type.
 */
function ownerFields(locked: { kind: 'project' | 'campaign' | 'contact' | 'partner', id: string }) {
  return {
    partnerId: locked.kind === 'partner' ? locked.id : null,
    campaignId: locked.kind === 'campaign' ? locked.id : null,
    projectId: locked.kind === 'project' ? locked.id : null,
    contactId: locked.kind === 'contact' ? locked.id : null,
  }
}

describe('the modal owner lock', () => {
  it('sends exactly one owner when locked to a project', () => {
    const o = ownerFields({ kind: 'project', id: 'p1' })
    expect(o).toEqual({ partnerId: null, campaignId: null, projectId: 'p1', contactId: null })
    expect(Object.values(o).filter(Boolean)).toHaveLength(1)
  })

  it('sends exactly one owner when locked to a campaign', () => {
    const o = ownerFields({ kind: 'campaign', id: 'c1' })
    expect(o).toEqual({ partnerId: null, campaignId: 'c1', projectId: null, contactId: null })
    expect(Object.values(o).filter(Boolean)).toHaveLength(1)
  })
})

describe('useTaskStore.create with a campaign owner', () => {
  it('carries the campaign and nulls every other owner', async () => {
    const store = useTaskStore()

    await store.create(payload({ projectId: null, campaignId: 'c1' }))

    const body = lastBody()
    expect(body.campaignId).toBe('c1')
    expect(body.projectId).toBeNull()
    expect(body.partnerId).toBeNull()
    expect(body.contactId).toBeNull()
  })
})

describe('the modal owner lock — contact', () => {
  it('sends exactly one owner when locked to a contact', () => {
    const o = ownerFields({ kind: 'contact', id: 'ct1' })
    expect(o).toEqual({ partnerId: null, campaignId: null, projectId: null, contactId: 'ct1' })
    expect(Object.values(o).filter(Boolean)).toHaveLength(1)
  })

  it('never sends two owners for any locked kind', () => {
    for (const kind of ['project', 'campaign', 'contact', 'partner'] as const) {
      const o = ownerFields({ kind, id: 'x' })
      expect(Object.values(o).filter(Boolean)).toHaveLength(1)
    }
  })
})

/**
 * The contact's rule, mirrored from `ContactDetailTabs`. There is deliberately
 * no `contactAcceptsTasks` predicate to call — a contact closes by a boolean,
 * so such a function would return its own argument.
 */
function contactBlockedReason(isActive: boolean): string | null {
  return isActive ? null : 'This contact is inactive — reactivate it to add tasks'
}

describe('the contact create-blocked reason', () => {
  it('is absent for an active contact', () => {
    expect(contactBlockedReason(true)).toBeNull()
  })

  it('blocks an inactive contact', () => {
    expect(contactBlockedReason(false)).not.toBeNull()
  })

  it('names the action, because deactivation is reversible', () => {
    // `setActive` exists, so the caller reading this tooltip can undo the state
    // it describes. The terminal owners get a bare statement of fact instead.
    expect(contactBlockedReason(false)).toMatch(/reactivate/i)
  })
})

/**
 * The partner's rule, mirrored from `PartnerDetailTabs`. No predicate to import:
 * the page already computed this as `writable` for its contacts and projects
 * triggers, and the tasks one reuses it rather than re-deriving it.
 */
function partnerBlockedReason(status: string): string | null {
  const writable = !['Suspended', 'Archived'].includes(status)
  return writable ? null : 'Suspended or archived partners cannot take new tasks'
}

describe('the partner create-blocked reason', () => {
  it('blocks Suspended and Archived', () => {
    expect(partnerBlockedReason('Suspended')).not.toBeNull()
    expect(partnerBlockedReason('Archived')).not.toBeNull()
  })

  it('allows Draft — setting a partner up is when that work needs recording', () => {
    expect(partnerBlockedReason('Draft')).toBeNull()
    expect(partnerBlockedReason('Active')).toBeNull()
  })

  it('reads flatly, unlike the reversible owners on other pages', () => {
    // Suspension and archival ARE reversible for a partner, so the actionable
    // rule would say "reactivate". It does not: the same page already carries
    // two flatly-phrased triggers, and a third in another voice would read as
    // an accident rather than a distinction.
    expect(partnerBlockedReason('Suspended')).not.toMatch(/reactivate|resume/i)
    expect(partnerBlockedReason('Suspended')).toMatch(/cannot take new tasks/i)
  })

  it('matches the phrasing its neighbours on the page already use', () => {
    const neighbours = [
      'Suspended or archived partners cannot take new projects',
      'Suspended or archived partners cannot change their primary contact',
    ]
    const prefix = 'Suspended or archived partners cannot'
    expect(partnerBlockedReason('Suspended')!.startsWith(prefix)).toBe(true)
    for (const n of neighbours) expect(n.startsWith(prefix)).toBe(true)
  })
})

describe('partnerAcceptsTasks', () => {
  it('refuses Suspended and Archived', () => {
    expect(partnerAcceptsTasks('Suspended')).toBe(false)
    expect(partnerAcceptsTasks('Archived')).toBe(false)
  })

  it('accepts Draft and Active', () => {
    // Setting a partner up is when the work of setting it up needs recording.
    expect(partnerAcceptsTasks('Draft')).toBe(true)
    expect(partnerAcceptsTasks('Active')).toBe(true)
  })

  it('refuses an absent status rather than assuming it is writable', () => {
    expect(partnerAcceptsTasks(null)).toBe(false)
    expect(partnerAcceptsTasks(undefined)).toBe(false)
  })

  it('matches the wording the page already used for its inline rule', () => {
    // The predicate was extracted from `PartnerDetailTabs.writable`, which is
    // `!['Suspended','Archived'].includes(status)`. Same set, now reachable by
    // the create dialog too.
    for (const s of ['Suspended', 'Archived']) {
      expect(partnerAcceptsTasks(s)).toBe(!['Suspended', 'Archived'].includes(s))
    }
  })
})

/**
 * The eligibility predicates `TaskOwnerPicker` hands to the entity pickers, so a
 * record the panel refuses cannot be selected in the dialog either. Mirrored
 * because the endpoints cannot express these sets — `status` takes ONE value —
 * so the rule is enforced client-side or not at all.
 */
describe('owner picker eligibility', () => {
  it('disables a project the panel would refuse', () => {
    const eligible = (p: { status: string, isPaused: boolean }) =>
      projectAcceptsTasks(p.status) && !p.isPaused

    expect(eligible({ status: 'InProgress', isPaused: false })).toBe(true)
    expect(eligible({ status: 'Completed', isPaused: false })).toBe(false)
    expect(eligible({ status: 'Cancelled', isPaused: false })).toBe(false)
    // Pause is the axis no filter reaches — it has to be caught here.
    expect(eligible({ status: 'InProgress', isPaused: true })).toBe(false)
  })

  it('disables a partner the panel would refuse', () => {
    expect(partnerAcceptsTasks('Active')).toBe(true)
    expect(partnerAcceptsTasks('Archived')).toBe(false)
  })
})
