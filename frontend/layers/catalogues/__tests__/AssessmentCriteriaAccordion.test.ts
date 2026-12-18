// @vitest-environment nuxt
import { describe, expect, it } from 'vitest'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'

import AssessmentCriteriaAccordion from '~~/layers/catalogues/components/AssessmentCriteriaAccordion.vue'
import type { CatalogueRow } from '~~/layers/catalogues/types/catalogue-admin'
import type { AssessmentCriterion } from '~~/layers/catalogues/types/assessment-criteria'

// The identity layer's `auth.global` route middleware runs on every mounted
// route and, unmocked, calls the real `useAuth()` — which in this
// nuxt-environment sandbox never settles, hanging the whole file's `beforeAll`
// (see UserMenu.test.ts for the same fix). This component has nothing to do
// with auth; this just clears the runway so its own tests can mount at all.
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

/**
 * The REAL UAccordion renders, with `:unmount-on-hide="false"`, so a collapsed
 * panel's content stays in the DOM, hidden — every criterion is reachable
 * without clicking anything, and these assertions read the structure rather
 * than simulate a user expanding panels one by one.
 *
 * Panels are found by UAccordion's own item marker. Stubbing the accordion was
 * tried and removed: the components auto-resolve here, so the stubs were never
 * used and the selectors they implied were wrong.
 *
 * Buttons are found by UButton's own root marker (`data-slot="base"`), never
 * a bare `button` selector — the accordion renders its own header as a
 * `<button>` too (`data-slot="trigger"`), and a bare selector would count it
 * as a control this component offers.
 */
const PANEL = '[data-slot="item"]'
const TRIGGER = 'button[data-slot="trigger"]'
const BUTTON = 'button[data-slot="base"]'

function type(overrides: Partial<CatalogueRow> = {}): CatalogueRow {
  return {
    id: 't-ngo',
    name: 'NGO',
    isActive: true,
    createdOnUtc: '2026-01-01T00:00:00Z',
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  }
}

function criterion(overrides: Partial<AssessmentCriterion> = {}): AssessmentCriterion {
  return {
    id: 'c1',
    partnerTypeId: 't-ngo',
    name: 'Communication',
    isActive: true,
    createdOnUtc: '2026-01-01T00:00:00Z',
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  }
}

function mountAccordion(props: Record<string, unknown>) {
  return mountSuspended(AssessmentCriteriaAccordion, {
    props: { partnerTypes: [], criteria: [], ...props },
  })
}

describe('AssessmentCriteriaAccordion panels', () => {
  it('renders a panel for a partner type with NO criteria', async () => {
    // The reason this component is built from the types rather than the rows: a
    // type with none appears nowhere in the flat criteria list, and it is
    // precisely the panel someone opened this screen to fill.
    const wrapper = await mountAccordion({
      partnerTypes: [type({ id: 't-ngo', name: 'NGO' })],
      criteria: [],
      canManage: true,
    })

    expect(wrapper.findAll(PANEL)).toHaveLength(1)
    expect(wrapper.text()).toContain('No criteria yet for NGO.')
    expect(wrapper.text()).toContain('Add the First Criterion')
  })

  it('renders every type, including one with no criteria, when others have them', async () => {
    const wrapper = await mountAccordion({
      partnerTypes: [
        type({ id: 't-ngo', name: 'NGO' }),
        type({ id: 't-ind', name: 'Individual' }),
      ],
      criteria: [criterion({ partnerTypeId: 't-ngo' })],
    })

    expect(wrapper.findAll(PANEL)).toHaveLength(2)
    expect(wrapper.text()).toContain('Individual')
    expect(wrapper.text()).toContain('No criteria yet for Individual.')
  })

  it('shows a retired partner type with its criteria, marked retired', async () => {
    // A retired TYPE still holds criteria that still need curating — which is
    // why the types come from the admin route rather than the directory.
    const wrapper = await mountAccordion({
      partnerTypes: [type({ id: 't-old', name: 'Legacy', isActive: false })],
      criteria: [criterion({ partnerTypeId: 't-old', name: 'Governance' })],
    })

    expect(wrapper.text()).toContain('Legacy')
    expect(wrapper.text()).toContain('Governance')
    expect(wrapper.text()).toContain('Retired')
  })

  it('groups criteria under their own type only', async () => {
    const wrapper = await mountAccordion({
      partnerTypes: [
        type({ id: 't-ngo', name: 'NGO' }),
        type({ id: 't-gov', name: 'Government Agency' }),
      ],
      // The same name under two types — two independent rows, one per panel.
      criteria: [
        criterion({ id: 'c1', partnerTypeId: 't-ngo', name: 'Communication' }),
        criterion({ id: 'c2', partnerTypeId: 't-gov', name: 'Communication' }),
      ],
    })

    const panels = wrapper.findAll(PANEL)
    expect(panels[0]!.findAll('li')).toHaveLength(1)
    expect(panels[1]!.findAll('li')).toHaveLength(1)
  })
})

describe('AssessmentCriteriaAccordion toggling', () => {
  it('starts collapsed and opens panels independently', async () => {
    const wrapper = await mountAccordion({
      partnerTypes: [type({ id: 't-ngo', name: 'NGO' }), type({ id: 't-ind', name: 'Individual' })],
      criteria: [criterion({ partnerTypeId: 't-ngo' })],
    })
    const triggers = wrapper.findAll(TRIGGER)
    expect(triggers.map((t) => t.attributes('aria-expanded'))).toEqual(['false', 'false'])

    await triggers[0]!.trigger('click')
    await triggers[1]!.trigger('click')
    // `multiple`: opening the second leaves the first open.
    expect(triggers.map((t) => t.attributes('aria-expanded'))).toEqual(['true', 'true'])

    await triggers[0]!.trigger('click')
    expect(triggers.map((t) => t.attributes('aria-expanded'))).toEqual(['false', 'true'])
  })

  it('does not toggle the panel when a type control is pressed', async () => {
    const ngo = type({ id: 't-ngo', name: 'NGO' })
    const wrapper = await mountAccordion({ partnerTypes: [ngo], criteria: [], canManage: true })

    await wrapper.find('button[aria-label="Rename Type"]').trigger('click')

    expect(wrapper.emitted('editType')?.[0]?.[0]).toEqual(ngo)
    expect(wrapper.find(TRIGGER).attributes('aria-expanded')).toBe('false')
  })
})

describe('AssessmentCriteriaAccordion retired criteria', () => {
  it('hides retired criteria until the toggle asks for them', async () => {
    const props = {
      partnerTypes: [type()],
      criteria: [
        criterion({ id: 'c1', name: 'Communication' }),
        criterion({ id: 'c2', name: 'Distribution', isActive: false }),
      ],
    }

    const hidden = await mountAccordion(props)
    expect(hidden.findAll('li')).toHaveLength(1)

    const shown = await mountAccordion({ ...props, showRetired: true })
    expect(shown.findAll('li')).toHaveLength(2)
  })

  it('counts the ACTIVE criteria and says how many are retired', async () => {
    const wrapper = await mountAccordion({
      partnerTypes: [type()],
      criteria: [
        criterion({ id: 'c1', name: 'Communication' }),
        criterion({ id: 'c2', name: 'Distribution', isActive: false }),
      ],
    })

    // "2 criteria" over a list showing one would read as a defect in whichever
    // number the reader trusted less.
    expect(wrapper.text()).toContain('1 criterion · 1 retired')
  })

  it('says so when every criterion of a type is retired', async () => {
    const wrapper = await mountAccordion({
      partnerTypes: [type()],
      criteria: [criterion({ isActive: false })],
    })

    expect(wrapper.text()).toContain('Every criterion here is retired.')
  })
})

describe('AssessmentCriteriaAccordion permissions', () => {
  it('offers no controls to a read-only caller', async () => {
    const wrapper = await mountAccordion({
      partnerTypes: [type()],
      criteria: [criterion()],
      canManage: false,
    })

    expect(wrapper.findAll(BUTTON)).toHaveLength(0)
  })

  it('offers Retire and Restore, and nothing that claims to delete', async () => {
    const wrapper = await mountAccordion({
      partnerTypes: [type()],
      criteria: [
        criterion({ id: 'c1', name: 'Communication' }),
        criterion({ id: 'c2', name: 'Distribution', isActive: false }),
      ],
      canManage: true,
      showRetired: true,
    })

    const labels = wrapper.findAll(BUTTON).map((b) => b.text())
    expect(labels).toContain('Retire')
    expect(labels).toContain('Restore')
    expect(labels.join(' ').toLowerCase()).not.toContain('delete')
  })

  it('emits the owning type when Add is pressed, so the write knows its parent', async () => {
    const ngo = type({ id: 't-ngo', name: 'NGO' })
    const wrapper = await mountAccordion({ partnerTypes: [ngo], criteria: [], canManage: true })

    await wrapper.findAll(BUTTON).at(-1)!.trigger('click')

    expect(wrapper.emitted('add')?.[0]?.[0]).toEqual(ngo)
  })
})

describe('AssessmentCriteriaAccordion empty and loading', () => {
  it('skeletons while loading', async () => {
    const wrapper = await mountAccordion({ loading: true })
    // USkeleton marks itself `aria-busy`; nothing else in the accordion does.
    expect(wrapper.findAll('[aria-busy="true"]').length).toBeGreaterThan(0)
  })

  it('explains the dependency when there are no partner types at all', async () => {
    const wrapper = await mountAccordion({ partnerTypes: [], criteria: [] })
    expect(wrapper.text()).toContain('No partner types yet')
  })
})
