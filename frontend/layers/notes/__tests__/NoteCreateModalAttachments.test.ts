/**
 * The composer's submit with attachments: new files go up one by one BEFORE the note, and the note is written
 * only when every one of them landed. A partial failure writes nothing and turns the uploaded rows into existing
 * ones, so a retry never uploads the same file twice.
 *
 * Real stores against a mocked `useApi`, `uploadEach` mocked at its module so a test decides which file fails.
 * The field is stubbed to a controlled `v-model:rows`: its own behaviour is `NoteAttachmentsField.test.ts`'s.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { computed, defineComponent, h, nextTick } from 'vue'

const getMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
const successMock = vi.hoisted(() => vi.fn())
const uploadEachMock = vi.hoisted(() => vi.fn())

mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock, del: vi.fn() }))
mockNuxtImport('useAppToast', () => () => ({ success: successMock, error: vi.fn(), warn: vi.fn(), info: vi.fn() }))
mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: () => true,
  id: computed(() => 'u-me'),
  displayName: computed(() => 'Ana Silva'),
}))

vi.mock('~~/layers/shared/composables/useCataloguesStore', () => ({
  useCataloguesStore: () => ({ ensureLoaded: vi.fn(), options: () => [{ id: 'tt-1', name: 'Follow-up' }] }),
}))

vi.mock('~~/layers/documents/constants/document-upload', async (importOriginal) => ({
  ...(await importOriginal<object>()),
  uploadEach: uploadEachMock,
}))

import NoteCreateModal from '~~/layers/notes/components/NoteCreateModal.vue'
import { useNotesPanelStore } from '~~/layers/notes/stores/useNotesPanelStore'
import type { NoteAttachmentRow } from '~~/layers/notes/types/note-attachment-row'
import type { Document } from '~~/layers/documents/types/document'

/** What the modal last handed the field. */
let field: { rows: NoteAttachmentRow[], owner: unknown, disabled: boolean, emitRows: (r: NoteAttachmentRow[]) => void, emitType: (t: string) => void }

const FieldStub = defineComponent({
  name: 'NoteAttachmentsField',
  props: { rows: { type: Array, required: true }, documentTypeId: String, owner: Object, disabled: Boolean, typeError: String },
  emits: ['update:rows', 'update:documentTypeId'],
  setup(props, { emit }) {
    return () => {
      field = {
        rows: props.rows as NoteAttachmentRow[],
        owner: props.owner ?? null,
        disabled: props.disabled,
        emitRows: r => emit('update:rows', r),
        emitType: t => emit('update:documentTypeId', t),
      }
      return h('div', { 'data-testid': 'field-stub' })
    }
  },
})

const OwnerPickerStub = defineComponent({
  name: 'NoteOwnerPicker',
  props: { kind: String, ownerId: String },
  emits: ['update:kind', 'update:ownerId'],
  setup: () => () => h('div'),
})

const Passthrough = defineComponent({ setup: (_, { slots }) => () => h('div', slots.body?.()) })

function mountModal(props: Record<string, unknown> = {}) {
  return mount(NoteCreateModal, {
    props: { visible: true, ...props },
    global: {
      stubs: {
        UModal: Passthrough,
        UTextarea: true,
        UCheckbox: true,
        NoteOwnerPicker: OwnerPickerStub,
        NoteFollowUpFields: true,
        CatalogueSelect: true,
        NoteAttachmentsField: FieldStub,
      },
    },
  })
}

type Vm = { body: string, onSubmit: () => Promise<void>, onShow: () => void }

async function openLocked() {
  await useNotesPanelStore().loadForOwner('partner', 'p1')
  const wrapper = mountModal({ ownerKind: 'partner', ownerId: 'p1', ownerName: 'Acme Relief' })
  const vm = wrapper.vm as unknown as Vm
  vm.onShow()
  vm.body = 'Pump house photo and the quote.'
  await nextTick()
  return { wrapper, vm }
}

const pdf = (name: string) => new File(['%PDF'], name, { type: 'application/pdf' })
const newRow = (key: string, name: string): NoteAttachmentRow => ({ kind: 'new', key, file: pdf(name), title: name })
const stored = (id: string) => ({ id, title: id, originalFileName: `${id}.pdf`, contentType: 'application/pdf', sizeBytes: 1 }) as Document
const existingRow = (key: string, id: string): NoteAttachmentRow => ({ kind: 'existing', key, document: stored(id) })

async function attach(rows: NoteAttachmentRow[], typeId = 'dt-1') {
  field.emitRows(rows)
  field.emitType(typeId)
  await nextTick()
}

const lastBody = () => postMock.mock.calls.at(-1)![1] as Record<string, unknown>

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
  postMock.mockReset()
  postMock.mockResolvedValue({ id: 'n1' })
  successMock.mockReset()
  uploadEachMock.mockReset()
})

describe('submitting a note with attachments', () => {
  it('partial upload failure keeps uploaded rows as existing and creates no note', async () => {
    const { vm } = await openLocked()
    await attach([newRow('a', 'a.pdf'), newRow('b', 'b.pdf')])
    uploadEachMock.mockResolvedValue({ uploaded: [stored('d-a')], failed: [{ index: 1, error: 'Too big' }] })

    await vm.onSubmit()
    await flushPromises()

    expect(postMock).not.toHaveBeenCalled()
    expect(field.rows.map(r => r.kind)).toEqual(['existing', 'new'])
    expect(field.rows[0]).toMatchObject({ key: 'a', document: { id: 'd-a' } })
    expect(field.rows[1]).toMatchObject({ key: 'b', status: { state: 'failed', error: 'Too big' } })
  })

  it('retry after partial failure uploads only the failed row', async () => {
    const { vm } = await openLocked()
    await attach([newRow('a', 'a.pdf'), newRow('b', 'b.pdf')])
    uploadEachMock.mockResolvedValueOnce({ uploaded: [stored('d-a')], failed: [{ index: 1, error: 'Too big' }] })
    await vm.onSubmit()
    await flushPromises()

    uploadEachMock.mockResolvedValueOnce({ uploaded: [stored('d-b')], failed: [] })
    await vm.onSubmit()
    await flushPromises()

    const batch = uploadEachMock.mock.calls[1]![0] as { files: { file: File }[] }
    expect(batch.files.map(f => f.file.name)).toEqual(['b.pdf'])
    expect(lastBody().documentIds).toEqual(['d-a', 'd-b'])
  })

  it('uploads against the note owner, with the shared type', async () => {
    const { vm } = await openLocked()
    await attach([newRow('a', 'a.pdf')], 'dt-9')
    uploadEachMock.mockResolvedValue({ uploaded: [stored('d-a')], failed: [] })

    await vm.onSubmit()
    await flushPromises()

    const [batch, owner] = uploadEachMock.mock.calls[0]!
    expect(batch).toMatchObject({ documentTypeId: 'dt-9', description: null })
    expect(owner).toEqual({ field: 'partnerId', id: 'p1' })
  })

  it('success sends documentIds in row order and toasts N documents filed', async () => {
    const { vm } = await openLocked()
    await attach([existingRow('x', 'd-old'), newRow('a', 'a.pdf'), newRow('b', 'b.pdf')])
    uploadEachMock.mockResolvedValue({ uploaded: [stored('d-a'), stored('d-b')], failed: [] })

    await vm.onSubmit()
    await flushPromises()

    expect(lastBody().documentIds).toEqual(['d-old', 'd-a', 'd-b'])
    expect(successMock).toHaveBeenCalledWith('Note added · 2 documents filed')
  })

  it('only existing documents upload nothing and toast plainly', async () => {
    const { vm } = await openLocked()
    await attach([existingRow('x', 'd-old')])

    await vm.onSubmit()
    await flushPromises()

    expect(uploadEachMock).not.toHaveBeenCalled()
    expect(lastBody().documentIds).toEqual(['d-old'])
    expect(successMock).toHaveBeenCalledWith('Note added')
  })

  it('second submit while uploading is ignored', async () => {
    const { vm } = await openLocked()
    await attach([newRow('a', 'a.pdf')])
    let finish!: (v: unknown) => void
    uploadEachMock.mockReturnValue(new Promise((resolve) => { finish = resolve }))

    const first = vm.onSubmit()
    await nextTick()
    await vm.onSubmit()
    finish({ uploaded: [stored('d-a')], failed: [] })
    await first
    await flushPromises()

    expect(uploadEachMock).toHaveBeenCalledTimes(1)
    expect(postMock).toHaveBeenCalledTimes(1)
  })

  it('a new file without a type uploads nothing', async () => {
    const { vm } = await openLocked()
    field.emitRows([newRow('a', 'a.pdf')])
    await nextTick()

    await vm.onSubmit()
    await flushPromises()

    expect(uploadEachMock).not.toHaveBeenCalled()
    expect(postMock).not.toHaveBeenCalled()
  })

  it('a blank title uploads nothing and marks the row', async () => {
    const { vm } = await openLocked()
    await attach([{ ...newRow('a', 'a.pdf'), title: '  ' } as NoteAttachmentRow])

    await vm.onSubmit()
    await flushPromises()

    expect(uploadEachMock).not.toHaveBeenCalled()
    expect(field.rows[0]).toMatchObject({ titleError: 'A title is required' })
  })
})

describe('the field follows the owner', () => {
  it('is active immediately in locked mode', async () => {
    await openLocked()
    expect(field.owner).toEqual({ kind: 'partner', id: 'p1' })
    expect(field.disabled).toBe(false)
  })

  it('has no owner in open mode until one is picked', async () => {
    const wrapper = mountModal()
    ;(wrapper.vm as unknown as Vm).onShow()
    await nextTick()
    expect(field.owner).toBeNull()

    const picker = wrapper.findComponent(OwnerPickerStub)
    picker.vm.$emit('update:kind', 'campaign')
    picker.vm.$emit('update:ownerId', 'c1')
    await nextTick()

    expect(field.owner).toEqual({ kind: 'campaign', id: 'c1' })
  })
})
