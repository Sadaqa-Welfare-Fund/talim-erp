import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mount } from '@vue/test-utils'
import { defineComponent, h } from 'vue'

/** Whether the viewer holds `srm:tasks.read` — reassigned per test. */
const canReadTasks = vi.hoisted(() => ({ value: true }))

vi.mock('~~/layers/shared/composables/useSrmAccess', () => ({
  useSrmAccess: () => ({
    canRead: (resource: string) => (resource === 'tasks' ? canReadTasks.value : true),
  }),
}))

import NoteEntry from '~~/layers/notes/components/NoteEntry.vue'
import type { Note } from '~~/layers/notes/types/note'

/**
 * What a feed entry says about a note's incident flag and its follow-up.
 *
 * THE THREE FOLLOW-UP STATES are the point of this file, and the third is the
 * one worth protecting: a note reporting that a follow-up was required with no
 * task carrying it must NOT read as a note that needed nothing. The flag is what
 * the note recorded when it was written and the reference is what exists now —
 * `note-api` states the two are not derivable from each other.
 *
 * The link gate is asserted separately from the content: a caller without
 * `srm:tasks.read` still learns the follow-up's status, because that is not the
 * part being withheld. Only the navigation is.
 */

const NuxtLinkStub = defineComponent({
  props: { to: { type: String, required: true } },
  setup: (props, { slots }) => () => h('a', { href: props.to }, slots.default?.()),
})

function note(overrides: Partial<Note> = {}): Note {
  return {
    id: 'n1',
    body: 'Delivery van turned away at the border.',
    author: { id: 'u-me', name: 'Felipe A' },
    partner: { id: 'p1', name: 'Acme Relief' },
    campaign: null,
    project: null,
    contact: null,
    task: null,
    isIncident: false,
    followUpRequired: false,
    followUp: null,
    tags: [],
    createdOnUtc: '2026-07-29T14:22:10.482Z',
    createdBy: null,
    ...overrides,
  } as Note
}

function mountEntry(n: Note) {
  return mount(NoteEntry, {
    props: { note: n },
    global: { stubs: { NuxtLink: NuxtLinkStub, Button: true } },
  })
}

beforeEach(() => {
  canReadTasks.value = true
})

describe('the incident badge', () => {
  it('appears on an incident', () => {
    expect(mountEntry(note({ isIncident: true })).text()).toContain('Incident')
  })

  it('is absent otherwise', () => {
    expect(mountEntry(note()).text()).not.toContain('Incident')
  })

  it('is independent of the follow-up', () => {
    const text = mountEntry(note({ isIncident: true, followUpRequired: false })).text()

    expect(text).toContain('Incident')
    expect(text).not.toContain('Follow-up')
  })
})

describe('the follow-up chip', () => {
  const withTask = note({
    followUpRequired: true,
    followUp: { id: 't1', title: 'Chase the border refusal', status: { id: 'Pending', name: 'Pending' } },
  })

  it('shows the task and its status, and links to it', () => {
    const wrapper = mountEntry(withTask)

    expect(wrapper.text()).toContain('Chase the border refusal')
    expect(wrapper.text()).toContain('Pending')
    expect(wrapper.find('a[href="/tasks/t1"]').exists()).toBe(true)
  })

  /**
   * The status survives the missing grant. A reader may legitimately learn that
   * a note was followed up and whether it is still outstanding without being
   * entitled to open the task — the same rule the interaction feed applies to
   * its subjects.
   */
  it('renders without a link when the viewer cannot read tasks', () => {
    canReadTasks.value = false
    const wrapper = mountEntry(withTask)

    expect(wrapper.text()).toContain('Chase the border refusal')
    expect(wrapper.text()).toContain('Pending')
    expect(wrapper.find('a[href="/tasks/t1"]').exists()).toBe(false)
  })

  it('says a follow-up was required when no task carries it', () => {
    const wrapper = mountEntry(note({ followUpRequired: true, followUp: null }))

    expect(wrapper.text()).toContain('Follow-up required')
    // Nothing to state and nowhere to go.
    expect(wrapper.find('a[href^="/tasks/"]').exists()).toBe(false)
    expect(wrapper.text()).not.toContain('Pending')
  })

  it('says nothing when no follow-up was required', () => {
    expect(mountEntry(note()).text()).not.toContain('Follow-up')
  })

  /**
   * The owner chip is the note's OWNER — *this note is about that task* — and
   * points the opposite way from the follow-up. A note carrying one must not be
   * read as carrying the other; they are separate fields and this asserts the
   * separation survives the markup.
   */
  it('is not confused with a task-owned note', () => {
    const wrapper = mountEntry(note({
      partner: null,
      task: { id: 't-owner', name: 'Quarterly review' },
      followUpRequired: false,
      followUp: null,
    }))

    expect(wrapper.text()).not.toContain('Follow-up')
  })
})
