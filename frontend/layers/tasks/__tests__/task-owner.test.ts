import { describe, expect, it } from 'vitest'
import { taskOwner } from '~~/layers/tasks/constants/task-owner'
import { entity } from '~~/layers/shared/theme/tokens'
import type { TaskListItem } from '~~/layers/tasks/types/task'

/** A task with no owner of any kind — the free-standing case. */
function task(overrides: Partial<TaskListItem> = {}): TaskListItem {
  return {
    id: 't1',
    title: 'Review partner application',
    description: null,
    dueAt: '2026-08-05T14:00:00+00:00',
    taskType: null,
    priority: null,
    status: null,
    assignee: null,
    isOverdue: false,
    isBlocked: false,
    partner: null,
    campaign: null,
    project: null,
    contact: null,
    tags: [],
    createdOnUtc: '2026-07-27T23:34:20Z',
    ...overrides,
  }
}

describe('taskOwner', () => {
  it('resolves a partner owner to the partner detail route', () => {
    const owner = taskOwner(task({ partner: { id: 'p1', name: 'Brazil Education Network' } }))
    // `toEqual`, not `toMatchObject`: this pins the WHOLE shape, so a field added
    // to `TaskOwner` has to be acknowledged here rather than slipping in unseen.
    expect(owner).toEqual({
      kind: 'partner',
      id: 'p1',
      name: 'Brazil Education Network',
      icon: 'i-lucide-building-2',
      classes: entity.partner,
      to: '/partners/p1',
    })
  })

  it('carries the owner MODULE\'s colour, not the tasks one', () => {
    // A "Related to" cell mixes owner kinds, so the hue is what distinguishes
    // them at a glance. Taking `entity.task` here would paint every row violet
    // and say nothing.
    expect(taskOwner(task({ partner: { id: 'p1', name: 'X' } }))?.classes).toBe(entity.partner)
    expect(taskOwner(task({ campaign: { id: 'c1', name: 'X' } }))?.classes).toBe(entity.campaign)
    expect(taskOwner(task({ project: { id: 'pr1', name: 'X' } }))?.classes).toBe(entity.project)
    expect(taskOwner(task({ contact: { id: 'ct1', name: 'X' } }))?.classes).toBe(entity.contact)
  })

  it('resolves a campaign owner to the campaign detail route', () => {
    const owner = taskOwner(task({ campaign: { id: 'c1', name: 'Ramadan 2026' } }))
    expect(owner).toMatchObject({ kind: 'campaign', to: '/campaigns/c1', name: 'Ramadan 2026' })
  })

  it('resolves a project owner to the project detail route', () => {
    const owner = taskOwner(task({ project: { id: 'pr1', name: 'Water Wells' } }))
    expect(owner).toMatchObject({ kind: 'project', to: '/projects/pr1' })
  })

  it('resolves a contact owner to the contact detail route', () => {
    const owner = taskOwner(task({ contact: { id: 'ct1', name: 'Ana Souza' } }))
    expect(owner).toMatchObject({ kind: 'contact', to: '/contacts/ct1' })
  })

  it('returns null for a free-standing task', () => {
    // Unowned is a REAL state, not absent data — callers render the em dash.
    expect(taskOwner(task())).toBeNull()
  })

  it('returns a single owner in fixed order when a row is malformed', () => {
    // The backend guarantees at most one, so this never happens in practice.
    // The fixed order exists so a bad row degrades to one link, not four.
    const owner = taskOwner(task({
      partner: { id: 'p1', name: 'Partner' },
      campaign: { id: 'c1', name: 'Campaign' },
      contact: { id: 'ct1', name: 'Contact' },
    }))
    expect(owner).toMatchObject({ kind: 'partner', id: 'p1' })
  })

  it('gives every kind a distinct icon', () => {
    const icons = [
      taskOwner(task({ partner: { id: 'a', name: 'a' } }))!.icon,
      taskOwner(task({ campaign: { id: 'a', name: 'a' } }))!.icon,
      taskOwner(task({ project: { id: 'a', name: 'a' } }))!.icon,
      taskOwner(task({ contact: { id: 'a', name: 'a' } }))!.icon,
    ]
    expect(new Set(icons).size).toBe(4)
  })
})
