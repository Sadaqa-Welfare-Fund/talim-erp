// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// See PartnerApprovalActions.test.ts: unmocked, the global auth middleware hangs the nuxt sandbox.
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

const toast = vi.hoisted(() => ({ success: vi.fn(), error: vi.fn(), info: vi.fn(), warn: vi.fn() }))
mockNuxtImport('useAppToast', () => () => toast)
mockNuxtImport('useApi', () => () => ({ get: vi.fn(), post: vi.fn(), put: vi.fn() }))

import RecordTagsCard from '~~/layers/catalogues/components/RecordTagsCard.vue'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'

const DONOR = { id: 't1', name: 'Donor' }
const MEDIA = { id: 't2', name: 'Media' }

/**
 * The picker is stubbed: its menu is `CatalogueSelect`'s own concern, covered by its own tests. The stub shows
 * the ids it holds and adds `t3` on click, which is all the card needs from it.
 */
const CatalogueSelectStub = {
  name: 'CatalogueSelect',
  props: ['modelValue', 'catalogue', 'multiple', 'initial'],
  emits: ['update:modelValue'],
  template: `<button data-test="pick" :data-ids="(modelValue ?? []).join(',')"
    @click="$emit('update:modelValue', [...(modelValue ?? []), 't3'])">pick</button>`,
}

type Save = (ids: string[]) => Promise<{ isSuccess: boolean, error?: string }>

async function mountCard(opts: { tags?: typeof DONOR[], canManage?: boolean, save?: Save } = {}) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const ensureLoaded = vi.spyOn(useCataloguesStore(), 'ensureLoaded').mockResolvedValue(undefined as never)
  const save = vi.fn<Save>(opts.save ?? (async () => ({ isSuccess: true })))
  const wrapper = await mountSuspended(RecordTagsCard, {
    props: {
      tags: opts.tags ?? [DONOR, MEDIA],
      canManage: opts.canManage ?? true,
      entity: 'contact',
      subject: 'Amina Yusuf',
      save,
    },
    global: { plugins: [pinia], stubs: { CatalogueSelect: CatalogueSelectStub } },
    attachTo: document.body,
  })
  return { wrapper, save, ensureLoaded }
}

const panel = () => document.body.querySelector<HTMLElement>('[data-slot="content"]')
const pick = () => document.body.querySelector<HTMLButtonElement>('[data-test="pick"]')
const panelButton = (label: string) =>
  [...document.body.querySelectorAll<HTMLButtonElement>('[data-slot="content"] button')]
    .find(b => b.textContent?.trim() === label)

async function click(el: HTMLElement | null | undefined) {
  el!.click()
  await flushPromises()
}

async function openEditor(wrapper: Awaited<ReturnType<typeof mountCard>>['wrapper']) {
  await wrapper.find('[data-test="tags-add"]').trigger('click')
  await flushPromises()
}

beforeEach(() => {
  Object.values(toast).forEach(f => f.mockReset())
  document.body.innerHTML = ''
})

describe('RecordTagsCard', () => {
  it('counts the tags in its title and lists each as a chip', async () => {
    const { wrapper } = await mountCard()

    expect(wrapper.find('[data-test="tags-title"]').text()).toBe('Tags · 2')
    expect(wrapper.findAll('[data-test="tag-chip"]').map(c => c.text())).toEqual(['Donor', 'Media'])
  })

  it('says so when there are none', async () => {
    const { wrapper } = await mountCard({ tags: [] })

    expect(wrapper.find('[data-test="tags-title"]').text()).toBe('Tags · 0')
    expect(wrapper.find('[data-test="tags-empty"]').exists()).toBe(true)
  })

  it('is read-only for a reader: no add button, no remove buttons', async () => {
    const { wrapper } = await mountCard({ canManage: false })

    expect(wrapper.find('[data-test="tags-add"]').exists()).toBe(false)
    expect(wrapper.find('[data-test="tag-remove"]').exists()).toBe(false)
    expect(wrapper.findAll('[data-test="tag-chip"]')).toHaveLength(2)
  })

  it('removes a tag straight from its chip, saving the rest', async () => {
    const { wrapper, save } = await mountCard()

    await wrapper.findAll('[data-test="tag-remove"]')[0]!.trigger('click')
    await flushPromises()

    expect(save).toHaveBeenCalledWith(['t2'])
    expect(toast.success).toHaveBeenCalledWith('Tag removed', 'Donor')
  })

  it('reports a failed removal', async () => {
    const { wrapper } = await mountCard({ save: async () => ({ isSuccess: false, error: 'Nope' }) })

    await wrapper.findAll('[data-test="tag-remove"]')[0]!.trigger('click')
    await flushPromises()

    expect(toast.error).toHaveBeenCalledWith('The tag could not be removed', 'Nope')
  })

  it('opens the editor with the current tags picked and loads the tag catalogue', async () => {
    const { wrapper, ensureLoaded } = await mountCard()

    await openEditor(wrapper)

    expect(panel()).not.toBeNull()
    expect(pick()!.dataset.ids).toBe('t1,t2')
    expect(ensureLoaded).toHaveBeenCalledWith(['tag'])
  })

  it('keeps Save disabled until the pick changes', async () => {
    const { wrapper } = await mountCard()
    await openEditor(wrapper)

    expect(panelButton('Save')!.disabled).toBe(true)
    await click(pick())
    expect(panelButton('Save')!.disabled).toBe(false)
  })

  it('saves the new pick and closes', async () => {
    const { wrapper, save } = await mountCard()
    await openEditor(wrapper)
    await click(pick())

    await click(panelButton('Save'))

    expect(save).toHaveBeenCalledWith(['t1', 't2', 't3'])
    expect(toast.success).toHaveBeenCalledWith('Tags updated', 'Amina Yusuf')
    expect(panel()).toBeNull()
  })

  it('stays open with the error when the save fails', async () => {
    const { wrapper } = await mountCard({ save: async () => ({ isSuccess: false, error: 'A retired tag cannot be newly assigned.' }) })
    await openEditor(wrapper)
    await click(pick())

    await click(panelButton('Save'))

    expect(panel()!.textContent).toContain('A retired tag cannot be newly assigned.')
  })

  it('drops an unsaved pick when reopened', async () => {
    const { wrapper } = await mountCard()
    await openEditor(wrapper)
    await click(pick())
    await click(panelButton('Cancel'))

    await openEditor(wrapper)

    expect(pick()!.dataset.ids).toBe('t1,t2')
  })
})
