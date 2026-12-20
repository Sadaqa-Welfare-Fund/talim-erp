/**
 * The attachments field of the note composer: who sees which action, the cap of ten, the seeded titles and the
 * document type that only a new file needs. The picker behind "Choose existing" is `NoteAttachmentPicker`'s own
 * file; here it is stubbed.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { mount } from '@vue/test-utils'
import { defineComponent, h, nextTick, ref } from 'vue'

const grants = vi.hoisted(() => ({ value: new Set<string>() }))
const warnMock = vi.hoisted(() => vi.fn())

mockNuxtImport('useMyAccess', () => () => ({ hasPermission: (key: string) => grants.value.has(key) }))
mockNuxtImport('useAppToast', () => () => ({ success: vi.fn(), error: vi.fn(), warn: warnMock, info: vi.fn() }))

import NoteAttachmentsField from '~~/layers/notes/components/NoteAttachmentsField.vue'
import type { NoteAttachmentRow } from '~~/layers/notes/types/note-attachment-row'

const PickerStub = defineComponent({
  name: 'NoteAttachmentPicker',
  props: { owner: Object, chosenIds: Array },
  setup: () => () => h('div', { 'data-testid': 'picker-stub' }),
})

/** A native button standing in for UButton: label, disabled and click are what the field relies on. */
const ButtonStub = defineComponent({
  props: { label: String, disabled: Boolean },
  emits: ['click'],
  setup: (props, { emit, attrs }) => () => h('button', {
    ...attrs,
    type: 'button',
    disabled: props.disabled,
    onClick: () => emit('click'),
  }, props.label),
})

const OWNER = { kind: 'partner' as const, id: 'p1' }

function mountField(props: { rows?: NoteAttachmentRow[], owner?: typeof OWNER | null, disabled?: boolean } = {}) {
  const rows = ref<NoteAttachmentRow[]>(props.rows ?? [])
  const documentTypeId = ref<string | null>(null)
  const wrapper = mount(NoteAttachmentsField, {
    props: {
      'rows': rows.value,
      'onUpdate:rows': (v: NoteAttachmentRow[]) => { rows.value = v; wrapper.setProps({ rows: v }) },
      'documentTypeId': documentTypeId.value,
      'onUpdate:documentTypeId': (v: string | null) => { documentTypeId.value = v },
      'owner': props.owner === undefined ? OWNER : props.owner,
      'disabled': props.disabled ?? false,
    },
    global: { stubs: { NoteAttachmentPicker: PickerStub, CatalogueSelect: true, UInput: true, UButton: ButtonStub } },
  })
  return { wrapper, rows }
}

const pdf = (name: string) => new File(['%PDF'], name, { type: 'application/pdf' })

async function pick(wrapper: ReturnType<typeof mountField>['wrapper'], files: File[]) {
  const input = wrapper.find('input[type="file"]')
  Object.defineProperty(input.element, 'files', { value: files, configurable: true })
  await input.trigger('change')
  await nextTick()
}

beforeEach(() => {
  grants.value = new Set(['srm:documents.manage'])
  warnMock.mockReset()
})

describe('who sees the field', () => {
  it('is hidden without any documents permission', () => {
    grants.value = new Set()
    expect(mountField().wrapper.find('[data-testid="note-attachments-field"]').exists()).toBe(false)
  })

  it('offers both actions with documents.manage', () => {
    const { wrapper } = mountField()
    expect(wrapper.find('[data-testid="attachments-upload"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="attachments-choose"]').exists()).toBe(true)
  })

  it('offers only Choose existing with documents.read', () => {
    grants.value = new Set(['srm:documents.read'])
    const { wrapper } = mountField()
    expect(wrapper.find('[data-testid="attachments-upload"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="attachments-choose"]').exists()).toBe(true)
  })
})

describe('the record comes first', () => {
  it('is disabled with a hint until the owner is chosen', () => {
    const { wrapper } = mountField({ owner: null })
    expect(wrapper.text()).toContain('Choose what the note is about first')
    expect(wrapper.find('[data-testid="attachments-upload"]').attributes('disabled')).toBeDefined()
    expect(wrapper.find('[data-testid="attachments-choose"]').attributes('disabled')).toBeDefined()
  })
})

describe('adding files', () => {
  it('seeds each title from the file name and counts the rows', async () => {
    const { wrapper, rows } = mountField()
    await pick(wrapper, [pdf('Quote.final.pdf')])

    expect(rows.value).toHaveLength(1)
    expect(rows.value[0]).toMatchObject({ kind: 'new', title: 'Quote.final' })
    expect(wrapper.find('[data-testid="attachments-count"]').text()).toBe('1 of 10')
  })

  it('adds ten of eleven files and says why the last was refused', async () => {
    const { wrapper, rows } = mountField()
    await pick(wrapper, Array.from({ length: 11 }, (_, i) => pdf(`f${i}.pdf`)))

    expect(rows.value).toHaveLength(10)
    expect(warnMock).toHaveBeenCalledWith('f10.pdf was not added', 'A note can carry at most 10 documents.')
  })

  it('refuses a file the upload would refuse', async () => {
    const { wrapper, rows } = mountField()
    await pick(wrapper, [new File(['x'], 'virus.exe')])

    expect(rows.value).toHaveLength(0)
    expect(warnMock).toHaveBeenCalledWith('virus.exe was not added', expect.stringContaining('.exe files are not accepted'))
  })

  it('disables both actions at ten', () => {
    const rows = Array.from({ length: 10 }, (_, i): NoteAttachmentRow => ({ kind: 'new', key: `k${i}`, file: pdf(`f${i}.pdf`), title: `f${i}` }))
    const { wrapper } = mountField({ rows })
    expect(wrapper.find('[data-testid="attachments-upload"]').attributes('disabled')).toBeDefined()
    expect(wrapper.find('[data-testid="attachments-choose"]').attributes('disabled')).toBeDefined()
  })
})

describe('the document type', () => {
  it('appears only while a new file is listed', async () => {
    const { wrapper } = mountField()
    expect(wrapper.find('[data-testid="attachments-type"]').exists()).toBe(false)

    await pick(wrapper, [pdf('a.pdf')])

    expect(wrapper.find('[data-testid="attachments-type"]').exists()).toBe(true)
  })
})

describe('removing', () => {
  it('drops the row', async () => {
    const { wrapper, rows } = mountField({ rows: [{ kind: 'new', key: 'k1', file: pdf('a.pdf'), title: 'a' }] })
    await wrapper.find('[data-testid="attachment-remove"]').trigger('click')
    expect(rows.value).toEqual([])
  })
})

describe('each row leads with the file thumb', () => {
  it('shows the PDF icon for a picked PDF', async () => {
    const { wrapper } = mountField()
    await pick(wrapper, [pdf('Quote.pdf')])

    expect(wrapper.find('[data-testid="attachment-row"] [data-test="document-thumb-file"]').attributes('src')).toBe('/file-icons/pdf.svg')
  })

  it('shows a stored image itself for an existing document', async () => {
    const photo = { id: 'd9', title: 'Site', originalFileName: 'site.jpg', contentType: 'image/jpeg', sizeBytes: 1 } as never
    const { wrapper } = mountField({ rows: [{ kind: 'existing', key: 'k1', document: photo }] })

    expect(wrapper.find('[data-testid="attachment-row"] [data-test="document-thumb-image"]').attributes('src'))
      .toBe('/api/proxy/api/documents/d9/content')
  })
})
