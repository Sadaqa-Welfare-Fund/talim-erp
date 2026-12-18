/**
 * "Choose existing": the documents a note may point at, from this record first and then any other. A search is
 * debounced, and a tile toggles the document in or out of the note.
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { flushPromises, mount } from '@vue/test-utils'
import { defineComponent, h, ref } from 'vue'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: vi.fn(), del: vi.fn() }))
mockNuxtImport('useMediaQuery', () => () => ref(false))

import NoteAttachmentPicker from '~~/layers/notes/components/NoteAttachmentPicker.vue'
import type { Document } from '~~/layers/documents/types/document'

function doc(id: string, title: string, owner: { kind: 'partner' | 'campaign', id: string, name: string }): Document {
  return {
    id,
    title,
    description: null,
    documentType: { id: 'dt-1', name: 'Quote' },
    uploadedBy: { id: 'u1', name: 'Ana Silva' },
    partner: owner.kind === 'partner' ? { id: owner.id, name: owner.name } : null,
    campaign: owner.kind === 'campaign' ? { id: owner.id, name: owner.name } : null,
    project: null,
    contact: null,
    task: null,
    originalFileName: `${id}.pdf`,
    contentType: 'application/pdf',
    sizeBytes: 2048,
    tags: [],
    notes: [],
    createdOnUtc: '2026-12-01T09:00:00Z',
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
  }
}

const HERE = doc('d-here', 'Pump house', { kind: 'partner', id: 'p1', name: 'Acme Relief' })
const ELSEWHERE = doc('d-else', 'Budget', { kind: 'campaign', id: 'c1', name: 'Winter appeal' })

/** A plain input standing in for UInput, keeping its v-model. */
const InputStub = defineComponent({
  props: { modelValue: { type: String, default: '' } },
  emits: ['update:modelValue'],
  setup: (props, { emit, attrs }) => () => h('input', {
    ...attrs,
    value: props.modelValue,
    onInput: (e: Event) => emit('update:modelValue', (e.target as HTMLInputElement).value),
  }),
})

const mountPicker = (chosenIds: string[] = []) => mount(NoteAttachmentPicker, {
  props: { owner: { kind: 'partner', id: 'p1' }, chosenIds },
  global: { stubs: { UInput: InputStub } },
})

beforeEach(() => {
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [ELSEWHERE, HERE], page: 1, pageSize: 50, totalCount: 2, totalPages: 1 })
})

afterEach(() => { vi.useRealTimers() })

describe('NoteAttachmentPicker', () => {
  it('loads documents softly on open', async () => {
    mountPicker()
    await flushPromises()

    expect(getMock).toHaveBeenCalledTimes(1)
    const [route, params, options] = getMock.mock.calls[0]!
    expect(route).toBe('/api/documents')
    expect(params).toMatchObject({ pageNumber: 1, pageSize: 50 })
    expect(options).toMatchObject({ forbidden: 'soft' })
  })

  it('groups this record first, then other records', async () => {
    const w = mountPicker()
    await flushPromises()

    const groups = w.findAll('[data-testid="picker-group"]')
    expect(groups.map(g => g.attributes('data-group'))).toEqual(['own', 'others'])
    expect(groups[0]!.text()).toContain('Pump house')
    expect(groups[1]!.text()).toContain('Budget')
    expect(groups[1]!.text()).toContain('Winter appeal')
  })

  it('searches once, 300 ms after the typing stops', async () => {
    vi.useFakeTimers()
    const w = mountPicker()
    await flushPromises()
    getMock.mockClear()

    const input = w.find('[data-testid="picker-search"]')
    await input.setValue('pu')
    await input.setValue('pump')
    vi.advanceTimersByTime(299)
    expect(getMock).not.toHaveBeenCalled()
    vi.advanceTimersByTime(1)
    await flushPromises()

    expect(getMock).toHaveBeenCalledTimes(1)
    expect(getMock.mock.calls[0]![1]).toMatchObject({ search: 'pump' })
  })

  it('emits toggle with the document, and marks a chosen one', async () => {
    const w = mountPicker(['d-else'])
    await flushPromises()

    const tiles = w.findAll('[data-testid="picker-tile"]')
    const chosen = tiles.find(t => t.text().includes('Budget'))!
    expect(chosen.attributes('aria-pressed')).toBe('true')

    await tiles.find(t => t.text().includes('Pump house'))!.trigger('click')
    expect(w.emitted('toggle')![0]).toEqual([HERE])
  })

  /** A PDF tile shows the PDF mark where an image would show itself. */
  it('fills each tile with the file thumb', async () => {
    const w = mountPicker()
    await flushPromises()

    expect(w.find('[data-test="document-thumb"] [data-test="document-thumb-file"]').attributes('src')).toBe('/file-icons/pdf.svg')
  })
})
