import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mount } from '@vue/test-utils'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'
import { computed, defineComponent, h, nextTick } from 'vue'

const postMock = vi.hoisted(() => vi.fn())
const successMock = vi.hoisted(() => vi.fn())
/** Which task types the catalogue reports — reassigned per test. */
const taskTypes = vi.hoisted(() => ({ value: [{ id: 'tt-1', name: 'Follow-up' }] }))
/** Whether the caller manages catalogues — every other permission is granted. Reassigned per test. */
const managesCatalogues = vi.hoisted(() => ({ value: false }))

mockNuxtImport('useApi', () => () => ({ get: vi.fn().mockResolvedValue({
  items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 0,
}), post: postMock, del: vi.fn() }))
mockNuxtImport('useAppToast', () => () => ({ success: successMock, error: vi.fn() }))

/**
 * The follow-up's assignee opens on the caller, whom the modal reads off `/me`
 * rather than the directory — so this stands in for that endpoint, not for a
 * user search. `mockNuxtImport` rather than `vi.mock`: the component calls it
 * bare, as an auto-import, so a module mock would never get a look-in.
 */
mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: (key: string) => key !== 'srm:catalogues.manage' || managesCatalogues.value,
  id: computed(() => 'u-me'),
  displayName: computed(() => 'Ana Silva'),
}))

vi.mock('~~/layers/shared/composables/useCataloguesStore', () => ({
  useCataloguesStore: () => ({
    ensureLoaded: vi.fn(),
    options: (key: string) => (key === 'taskType'
      ? taskTypes.value
      : [{ id: 'Medium', name: 'Medium' }, { id: 'High', name: 'High' }, { id: 'Low', name: 'Low' }]),
  }),
}))

import NoteCreateModal from '~~/layers/notes/components/NoteCreateModal.vue'
import { useNotesPanelStore } from '~~/layers/notes/stores/useNotesPanelStore'
import type { NoteOwnerKind } from '~~/layers/notes/types/note'

/**
 * The follow-up half of the note create modal: what reaches the payload, and the
 * state rules that decide it.
 *
 * MOUNTED WITH REAL STORES against a mocked `useApi`, so the assertions are on
 * the request body the endpoint would actually receive. Stubbing the stores
 * would test that the modal calls a function, which is not the part that can be
 * wrong — the payload's SHAPE is (an absent follow-up must contribute no key at
 * all, not an empty object).
 *
 * `NoteFollowUpFields` is stubbed to a controlled `v-model` so a test can fill
 * the section in one line. Its rendering belongs to its own file; what is under
 * test here is the modal's state.
 */

/** Captures the model so tests can read the prefilled priority back out. */
let fieldsModel: Record<string, unknown> | null = null

const FieldsStub = defineComponent({
  // `assignee` is declared so it lands as a PROP rather than a fallthrough attr,
  // which is what lets a test read back what the modal seeded.
  props: {
    modelValue: { type: Object, required: true },
    errors: { type: Object, default: () => ({}) },
    assignee: { type: Object, default: null },
  },
  emits: ['update:modelValue', 'priority-chosen'],
  setup(props) {
    fieldsModel = props.modelValue as Record<string, unknown>
    return () => h('div', { class: 'follow-up-fields' })
  },
})

const Passthrough = defineComponent({ setup: (_, { slots }) => () => h('div', slots.body?.()) })

/** A checkbox stub that behaves like a boolean UCheckbox. */
const CheckboxStub = defineComponent({
  props: { modelValue: { type: Boolean, default: false }, disabled: { type: Boolean, default: false } },
  emits: ['update:modelValue'],
  setup: (props, { emit }) => () => h('input', {
    type: 'checkbox',
    disabled: props.disabled,
    checked: props.modelValue,
    onChange: () => emit('update:modelValue', !props.modelValue),
  }),
})

function mountModal(props: Record<string, unknown> = {}) {
  return mount(NoteCreateModal, {
    props: { visible: true, ...props },
    global: {
      stubs: {
        UModal: Passthrough,
        UTextarea: true,
        UInput: true,
        Button: true,
        UCheckbox: CheckboxStub,
        NoteOwnerPicker: true,
        NoteFollowUpFields: FieldsStub,
        // The tag field is `noteTags.test.ts`'s; here it only has to stay out of the way.
        CatalogueSelect: true,
        // The attachments field is `NoteAttachmentsField.test.ts`'s and `NoteCreateModalAttachments.test.ts`'s.
        NoteAttachmentsField: true,
      },
    },
  })
}

/** `[incident, followUp]` — the order they render in. */
function checkboxes(wrapper: ReturnType<typeof mountModal>) {
  return wrapper.findAll('input[type="checkbox"]')
}

function lastBody(): Record<string, unknown> {
  return postMock.mock.calls.at(-1)![1] as Record<string, unknown>
}

/** Fills every required follow-up field through the stubbed model. */
function fillFollowUp() {
  Object.assign(fieldsModel!, {
    title: 'Chase the border refusal',
    taskTypeId: 'tt-1',
    dueAt: new Date('2026-08-17T09:00:00.000Z'),
    assigneeUserId: 'u-me',
  })
}

async function submit(wrapper: ReturnType<typeof mountModal>) {
  await (wrapper.vm as unknown as { onSubmit: () => Promise<void> }).onSubmit()
  await nextTick()
}

/**
 * Opens a modal locked to `kind`, with the show handler run.
 *
 * THE PANEL STORE IS PRIMED FIRST, and skipping it is a silent no-op rather than
 * an error: locked mode writes through `useNotesPanelStore.create`, which refuses
 * with "No record is selected" when no feed has been loaded — so every payload
 * assertion below would pass vacuously against a request that was never issued.
 * `loadForOwner` is what `NotesPanel` calls on mount, so this mirrors the real
 * sequence rather than reaching for the store's internals.
 */
async function open(kind: NoteOwnerKind = 'partner') {
  await useNotesPanelStore().loadForOwner(kind, 'o1')
  const wrapper = mountModal({ ownerKind: kind, ownerId: 'o1', ownerName: 'Acme Relief' })
  await (wrapper.vm as unknown as { onShow: () => void }).onShow()
  await nextTick()
  return wrapper
}

beforeEach(() => {
  setActivePinia(createPinia())
  postMock.mockReset()
  postMock.mockResolvedValue({ id: 'n1' })
  successMock.mockReset()
  fieldsModel = null
  taskTypes.value = [{ id: 'tt-1', name: 'Follow-up' }]
  managesCatalogues.value = false
})

describe('the payload', () => {
  it('sends no followUp key when none was requested', async () => {
    const wrapper = await open()
    ;(wrapper.vm as unknown as { body: string }).body = 'Routine check-in.'
    await submit(wrapper)

    expect(postMock).toHaveBeenCalledTimes(1)
    // Absent, not empty: `followUp: {}` is a 400, so the key must not exist.
    expect(lastBody()).not.toHaveProperty('followUp')
    expect(lastBody().isIncident).toBe(false)
  })

  it('sends the whole follow-up when one was requested', async () => {
    const wrapper = await open()
    ;(wrapper.vm as unknown as { body: string }).body = 'Van turned away.'
    await checkboxes(wrapper)[1]!.trigger('change')
    await nextTick()
    fillFollowUp()
    await submit(wrapper)

    expect(lastBody().followUp).toEqual({
      title: 'Chase the border refusal',
      // The one place the picker's Date crosses to the wire.
      dueAt: '2026-08-17T09:00:00.000Z',
      taskTypeId: 'tt-1',
      assigneeUserId: 'u-me',
      priority: 'Medium',
    })
  })

  it('carries the incident flag with no follow-up', async () => {
    const wrapper = await open()
    ;(wrapper.vm as unknown as { body: string }).body = 'Something went wrong.'
    await checkboxes(wrapper)[0]!.trigger('change')
    await submit(wrapper)

    expect(lastBody().isIncident).toBe(true)
    expect(lastBody()).not.toHaveProperty('followUp')
  })

  it('carries a follow-up with no incident flag', async () => {
    const wrapper = await open()
    ;(wrapper.vm as unknown as { body: string }).body = 'Needs chasing.'
    await checkboxes(wrapper)[1]!.trigger('change')
    await nextTick()
    fillFollowUp()
    await submit(wrapper)

    expect(lastBody().isIncident).toBe(false)
    expect(lastBody()).toHaveProperty('followUp')
  })

  it('drops the follow-up when the request is withdrawn', async () => {
    const wrapper = await open()
    ;(wrapper.vm as unknown as { body: string }).body = 'Changed my mind.'
    await checkboxes(wrapper)[1]!.trigger('change')
    await nextTick()
    fillFollowUp()
    await checkboxes(wrapper)[1]!.trigger('change')
    await nextTick()
    await submit(wrapper)

    expect(lastBody()).not.toHaveProperty('followUp')
  })
})

describe('a note about a task', () => {
  it('opens with the follow-up control disabled and a reason', async () => {
    const wrapper = await open('task')

    expect(checkboxes(wrapper)[1]!.attributes('disabled')).toBeDefined()
    expect(wrapper.text()).toContain('cannot own another task')
  })

  it('leaves the incident control alone', async () => {
    const wrapper = await open('task')

    expect(checkboxes(wrapper)[0]!.attributes('disabled')).toBeUndefined()
  })

  it('still writes the note', async () => {
    const wrapper = await open('task')
    ;(wrapper.vm as unknown as { body: string }).body = 'Note about a task.'
    await submit(wrapper)

    expect(postMock).toHaveBeenCalledTimes(1)
    expect(lastBody()).not.toHaveProperty('followUp')
  })
})

describe('an empty task type catalogue', () => {
  beforeEach(() => {
    taskTypes.value = []
  })

  it('disables the follow-up control and says why', async () => {
    const wrapper = await open()

    expect(checkboxes(wrapper)[1]!.attributes('disabled')).toBeDefined()
    expect(wrapper.text()).toContain('No task types have been configured')
  })

  /**
   * The deliberate difference from `TaskCreateModal`, where an empty catalogue
   * blocks the whole dialog. A note can exist without a task type; refusing to
   * write one would make a missing catalogue entry cost the caller the thing
   * they came here for.
   */
  it('leaves the note writable', async () => {
    const wrapper = await open()
    ;(wrapper.vm as unknown as { body: string }).body = 'Still writable.'
    await submit(wrapper)

    expect(postMock).toHaveBeenCalledTimes(1)
  })

  /**
   * Change 5 (2026-11-30): the follow-up's type field creates a missing type for a catalogue manager, so the empty
   * catalogue is no reason to withhold the follow-up from them.
   */
  it('leaves the follow-up open to a catalogue manager, who can create the type there', async () => {
    managesCatalogues.value = true
    const wrapper = await open()

    expect(checkboxes(wrapper)[1]!.attributes('disabled')).toBeUndefined()
    expect(wrapper.text()).not.toContain('No task types have been configured')
  })

  it('still refuses a follow-up on a task owner, catalogue manager or not', async () => {
    managesCatalogues.value = true
    const wrapper = await open('task')

    expect(checkboxes(wrapper)[1]!.attributes('disabled')).toBeDefined()
  })
})

describe('the priority prefill', () => {
  it('moves the field while it is untouched', async () => {
    const wrapper = await open()
    await checkboxes(wrapper)[1]!.trigger('change')
    await nextTick()

    expect(fieldsModel!.priority).toBe('Medium')

    await checkboxes(wrapper)[0]!.trigger('change')
    await nextTick()

    expect(fieldsModel!.priority).toBe('High')
  })

  /**
   * THE TRAP. Without this the bug is invisible on every path but the one that
   * matters: the caller deliberately picks Low on something they then mark as an
   * incident, and the field silently jumps to High — making an editable control
   * a lie about what gets recorded, because the server records what is sent and
   * derives nothing from the flag.
   */
  it('does not move a priority the caller chose', async () => {
    const wrapper = await open()
    await checkboxes(wrapper)[1]!.trigger('change')
    await nextTick()

    fieldsModel!.priority = 'Low'
    ;(wrapper.vm as unknown as { priorityTouched: boolean }).priorityTouched = true

    await checkboxes(wrapper)[0]!.trigger('change')
    await nextTick()

    expect(fieldsModel!.priority).toBe('Low')
  })

  it('does not move it when the incident flag is cleared either', async () => {
    const wrapper = await open()
    await checkboxes(wrapper)[0]!.trigger('change')
    await checkboxes(wrapper)[1]!.trigger('change')
    await nextTick()

    fieldsModel!.priority = 'Low'
    ;(wrapper.vm as unknown as { priorityTouched: boolean }).priorityTouched = true

    await checkboxes(wrapper)[0]!.trigger('change')
    await nextTick()

    expect(fieldsModel!.priority).toBe('Low')
  })

  it('sends the chosen priority on an incident', async () => {
    const wrapper = await open()
    ;(wrapper.vm as unknown as { body: string }).body = 'Van turned away.'
    await checkboxes(wrapper)[0]!.trigger('change')
    await checkboxes(wrapper)[1]!.trigger('change')
    await nextTick()
    fillFollowUp()
    fieldsModel!.priority = 'Low'
    await submit(wrapper)

    expect((lastBody().followUp as Record<string, unknown>).priority).toBe('Low')
  })
})

describe('submitting an incomplete follow-up', () => {
  it('issues no request and names the offending fields', async () => {
    const wrapper = await open()
    ;(wrapper.vm as unknown as { body: string }).body = 'Body is fine.'
    await checkboxes(wrapper)[1]!.trigger('change')
    await nextTick()
    // Title only — the other two are still blank. The assignee is NOT among them:
    // it opens seeded with the caller, which is what the section below pins.
    fieldsModel!.title = 'Chase it'
    await submit(wrapper)

    expect(postMock).not.toHaveBeenCalled()

    const errors = (wrapper.vm as unknown as { followUpErrors: Record<string, string> }).followUpErrors
    expect(errors).toHaveProperty('taskTypeId')
    expect(errors).toHaveProperty('dueAt')
    expect(errors).not.toHaveProperty('assigneeUserId')
    expect(errors).not.toHaveProperty('title')
  })
})

/**
 * The follow-up opens assigned to whoever is writing the note.
 *
 * Somebody writing "chase the signed agreement" is usually the person who will
 * chase it, so an empty assignee asked a question whose answer was almost always
 * the one asking. Read off `/me`, so no directory permission is involved.
 *
 * THE MODEL ALONE WOULD NOT BE ENOUGH, which is why the `assignee` prop is
 * asserted too: `UserPicker` takes its display from `initial` at mount and
 * ignores an id pushed in later, so seeding only the model would have put the
 * right value on the wire behind a control that looked empty.
 */
describe('the follow-up assignee', () => {
  it('opens seeded with the caller', async () => {
    const wrapper = await open()
    await checkboxes(wrapper)[1]!.trigger('change')
    await nextTick()

    expect(fieldsModel!.assigneeUserId).toBe('u-me')
    expect(wrapper.findComponent(FieldsStub).props('assignee'))
      .toEqual({ id: 'u-me', name: 'Ana Silva' })
  })

  it('sends the seeded assignee when nothing else is touched', async () => {
    const wrapper = await open()
    ;(wrapper.vm as unknown as { body: string }).body = 'Needs chasing.'
    await checkboxes(wrapper)[1]!.trigger('change')
    await nextTick()
    Object.assign(fieldsModel!, {
      title: 'Chase the border refusal',
      taskTypeId: 'tt-1',
      dueAt: new Date('2026-08-17T09:00:00.000Z'),
    })
    await submit(wrapper)

    expect((lastBody().followUp as Record<string, unknown>).assigneeUserId).toBe('u-me')
  })

  it('keeps a different assignee the caller picks', async () => {
    const wrapper = await open()
    ;(wrapper.vm as unknown as { body: string }).body = 'Someone else chases.'
    await checkboxes(wrapper)[1]!.trigger('change')
    await nextTick()
    fillFollowUp()
    fieldsModel!.assigneeUserId = 'u-other'
    await submit(wrapper)

    expect((lastBody().followUp as Record<string, unknown>).assigneeUserId).toBe('u-other')
  })
})

describe('a refused write', () => {
  it('keeps the body and every follow-up field', async () => {
    postMock.mockRejectedValueOnce(new Error('nope'))

    const wrapper = await open()
    ;(wrapper.vm as unknown as { body: string }).body = 'Prose worth keeping.'
    await checkboxes(wrapper)[1]!.trigger('change')
    await nextTick()
    fillFollowUp()
    await submit(wrapper)

    expect((wrapper.vm as unknown as { body: string }).body).toBe('Prose worth keeping.')
    expect(fieldsModel!.title).toBe('Chase the border refusal')
    expect(fieldsModel!.taskTypeId).toBe('tt-1')
    expect(fieldsModel!.assigneeUserId).toBe('u-me')
    expect(successMock).not.toHaveBeenCalled()
  })
})

/**
 * Open mode, where the owner is picked rather than inherited, and both halves of
 * the form can be wrong at once.
 *
 * The modal's own comment promises that a caller with both problems sees both.
 * `ownerChosen` is what ASSIGNS `errors`, so a return placed before it left the
 * owner problems uncomputed rather than merely unrendered, and the caller had to
 * submit twice to be told twice. It also chose the scroll target:
 * `scrollToFirstProblem` takes the first `.app-invalid` in the document and
 * `NoteOwnerPicker` renders above `NoteFollowUpFields`, so the combined case is
 * meant to land on the owner and could never reach it.
 */
describe('a submit with problems on both halves', () => {
  const ownerErrors = (w: ReturnType<typeof mountModal>) =>
    w.findComponent({ name: 'NoteOwnerPicker' }).props() as { kindInvalid: boolean, ownerInvalid: boolean }

  const followUpErrors = (w: ReturnType<typeof mountModal>) =>
    (w.vm as unknown as { followUpErrors: Record<string, string> }).followUpErrors

  /** No owner props: the picker renders instead of the locked banner. */
  async function openUnlocked() {
    const wrapper = mountModal()
    await (wrapper.vm as unknown as { onShow: () => void }).onShow()
    await nextTick()
    ;(wrapper.vm as unknown as { body: string }).body = 'Needs an owner and a title.'
    // Open the follow-up and leave every field blank.
    await checkboxes(wrapper)[1]!.trigger('change')
    await nextTick()
    return wrapper
  }

  it('reports the owner and the follow-up on the FIRST submit', async () => {
    const wrapper = await openUnlocked()

    await submit(wrapper)

    expect(postMock).not.toHaveBeenCalled()
    // The half that used to be skipped.
    expect(ownerErrors(wrapper).kindInvalid).toBe(true)
    // And the half that always reported.
    expect(followUpErrors(wrapper)).toHaveProperty('title')
  })

  it('still refuses when only the owner is missing', async () => {
    const wrapper = mountModal()
    await (wrapper.vm as unknown as { onShow: () => void }).onShow()
    await nextTick()
    ;(wrapper.vm as unknown as { body: string }).body = 'No follow-up at all.'

    await submit(wrapper)

    expect(postMock).not.toHaveBeenCalled()
    expect(ownerErrors(wrapper).kindInvalid).toBe(true)
    expect(followUpErrors(wrapper)).toEqual({})
  })
})
