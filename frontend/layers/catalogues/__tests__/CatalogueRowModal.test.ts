// @vitest-environment nuxt
import { describe, expect, it } from 'vitest'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'

import CatalogueRowModal from '~~/layers/catalogues/components/CatalogueRowModal.vue'
import { curatedByKey } from '~~/layers/catalogues/constants/catalogue-registry'
import type { CatalogueRow } from '~~/layers/catalogues/types/catalogue-admin'
import { ModalStub } from '~~/tests/helpers/modal-stub'

// The identity layer's `auth.global` route middleware runs on every mounted
// route and, unmocked, calls the real `useAuth()` — which in this
// nuxt-environment sandbox never settles, hanging the whole file's `beforeAll`
// (see UserMenu.test.ts for the same fix). This component has nothing to do
// with auth; this just clears the runway so its own tests can mount at all.
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))


const TAGS = curatedByKey('tag')!
const CURRENCIES = curatedByKey('currency')!

function existingRow(overrides: Partial<CatalogueRow> = {}): CatalogueRow {
  return {
    id: 'r1',
    name: 'urgent',
    isActive: true,
    createdOnUtc: '2026-01-01T00:00:00Z',
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  }
}

/**
 * Awaits a tick before handing the wrapper back. `enter` fires on mount and
 * SEEDS THE DRAFTS, so the first render is thrown away — an element grabbed
 * before that settles is detached, and clicking it does nothing at all rather
 * than failing loudly.
 */
async function mountModal(props: Record<string, unknown> = {}) {
  const wrapper = await mountSuspended(CatalogueRowModal, {
    props: { catalogue: TAGS, visible: true, ...props },
    global: {
      stubs: { UModal: ModalStub },
    },
  })
  await wrapper.vm.$nextTick()
  return wrapper
}

type Wrapper = Awaited<ReturnType<typeof mountModal>>

/**
 * Fields are typed into as DOM nodes: UInput's root is a wrapper, but its
 * native `input` carries the `input` listener that feeds the `v-model`, so a
 * `setValue` on it goes through the same path a keystroke does. The name and
 * code fields are the modal's only `input`s (the description is a textarea),
 * in row order.
 */
const fields = (w: Wrapper) => w.findAll('input')

async function type(w: Wrapper, index: number, value: string) {
  await fields(w)[index]!.setValue(value)
  await w.vm.$nextTick()
}

// UButton's root is a `button[data-slot="base"]`; matched by its text rather
// than a `label` prop, since it isn't a component this suite can import
// directly (Nuxt UI components resolve only through the real Nuxt app).
const buttonBy = (w: Wrapper, label: string) =>
  w.findAll('button[data-slot="base"]').find((b) => b.text() === label)

/**
 * By ICON, not by label. The submit button's label counts the draft — `Add`,
 * `Add 2`, `Save Changes` — and matching it by prefix silently picks
 * `Add Another` instead, which submits nothing and looks like a broken form.
 * `UIcon` is globally stubbed in tests (see `tests/helpers/stub-icon.ts`) as
 * `<u-icon-stub name="...">`, so the icon is matched there rather than on a
 * component prop this suite can't import directly.
 */
async function submit(w: Wrapper) {
  const button = w.findAll('button[data-slot="base"]').find((b) => b.find('[name="i-lucide-check"]').exists())
  await button!.trigger('click')
}

describe('CatalogueRowModal adding many', () => {
  it('collects several rows into ONE submit', async () => {
    const wrapper = await mountModal()

    await type(wrapper, 0, 'Alpha')
    await buttonBy(wrapper, 'Add Another')!.trigger('click')
    await type(wrapper, 1, 'Beta')
    await submit(wrapper)

    expect(wrapper.emitted('submit')).toHaveLength(1)
    expect(wrapper.emitted('submit')![0]![0]).toEqual([{ name: 'Alpha' }, { name: 'Beta' }])
  })

  it('drops a blank trailing row rather than refusing it', async () => {
    const wrapper = await mountModal()

    await type(wrapper, 0, 'Alpha')
    await buttonBy(wrapper, 'Add Another')!.trigger('click')
    // Second row left empty — how someone leaves the form.
    await submit(wrapper)

    expect(wrapper.emitted('submit')![0]![0]).toEqual([{ name: 'Alpha' }])
  })

  it('counts the rows in the submit label', async () => {
    const wrapper = await mountModal()

    await type(wrapper, 0, 'Alpha')
    await buttonBy(wrapper, 'Add Another')!.trigger('click')
    await type(wrapper, 1, 'Beta')

    expect(buttonBy(wrapper, 'Add 2')).toBeTruthy()
  })

  it('refuses a name repeated WITHIN the draft, and emits nothing', async () => {
    const wrapper = await mountModal()

    await type(wrapper, 0, 'Alpha')
    await buttonBy(wrapper, 'Add Another')!.trigger('click')
    await type(wrapper, 1, 'alpha')
    await submit(wrapper)

    // The server skips in-payload duplicates SILENTLY, so sending this would
    // report a typo as an outcome instead of preventing it.
    expect(wrapper.emitted('submit')).toBeUndefined()
    expect(wrapper.text()).toContain('Repeated in this list')
  })

  it('refuses a name the catalogue already holds', async () => {
    const wrapper = await mountModal({ existing: [existingRow({ name: 'urgent' })] })

    await type(wrapper, 0, 'URGENT')
    await submit(wrapper)

    expect(wrapper.emitted('submit')).toBeUndefined()
    expect(wrapper.text()).toContain('Already in this catalogue')
  })

  /**
   * Currencies carry no unique index on the name — two may both be "Dollar"
   * under different codes — so the check that protects every other catalogue
   * would refuse what the server accepts.
   */
  it('allows a duplicate currency name, since only the code is unique there', async () => {
    const wrapper = await mountModal({
      catalogue: CURRENCIES,
      existing: [existingRow({ name: 'Dollar', code: 'USD' })],
    })

    await type(wrapper, 0, 'Dollar')
    await type(wrapper, 1, 'aud')
    await submit(wrapper)

    expect(wrapper.emitted('submit')![0]![0]).toEqual([{ name: 'Dollar', code: 'AUD' }])
  })

  it('sends nothing at all when one row is invalid', async () => {
    const wrapper = await mountModal({ catalogue: CURRENCIES })

    await type(wrapper, 0, 'Dollar')
    await type(wrapper, 1, 'US') // two letters
    await submit(wrapper)

    expect(wrapper.emitted('submit')).toBeUndefined()
  })
})

describe('CatalogueRowModal editing', () => {
  it('shows the row alone and offers no way to add another', async () => {
    const wrapper = await mountModal({ row: existingRow({ name: 'urgent' }) })

    expect(fields(wrapper)).toHaveLength(1)
    expect(buttonBy(wrapper, 'Add Another')).toBeUndefined()
    expect(buttonBy(wrapper, 'Save Changes')).toBeTruthy()
  })

  it('emits one payload, so the page can PUT it by id', async () => {
    const wrapper = await mountModal({ row: existingRow({ name: 'urgent' }) })

    await type(wrapper, 0, 'urgent-review')
    await submit(wrapper)

    expect(wrapper.emitted('submit')![0]![0]).toEqual([{ name: 'urgent-review' }])
  })

  it('does not collide the edited row with itself on the duplicate check', async () => {
    const row = existingRow({ name: 'urgent' })
    const wrapper = await mountModal({ row, existing: [row] })

    await submit(wrapper)

    expect(wrapper.emitted('submit')![0]![0]).toEqual([{ name: 'urgent' }])
  })
})

describe('CatalogueRowModal opened from a field', () => {
  it('seeds the first row with the name the field was searching for', async () => {
    const wrapper = await mountModal({ catalogue: curatedByKey('campaignType')!, initialName: '  Zakat  ' })

    expect((fields(wrapper)[0]!.element as HTMLInputElement).value).toBe('Zakat')
  })

  it('ignores the seed when renaming a row', async () => {
    const wrapper = await mountModal({ row: existingRow(), initialName: 'Zakat' })

    expect((fields(wrapper)[0]!.element as HTMLInputElement).value).toBe('urgent')
  })
})
