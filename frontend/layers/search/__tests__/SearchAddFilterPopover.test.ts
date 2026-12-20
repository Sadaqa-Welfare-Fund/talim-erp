/**
 * The "Add filter" body: Field → Condition → Values, "Add to", the
 * applicability warning and the limits. Real Pinia stores over a mocked
 * `useApi`; the fields registry is the fixture.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { defineComponent, h } from 'vue'

const perms = vi.hoisted(() => ({ value: [] as string[] }))
const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: (p: string) => perms.value.includes(p) }))
mockNuxtImport('useApi', () => () => ({ get: getMock, post: vi.fn() }))

import SearchAddFilterPopover from '../components/SearchAddFilterPopover.vue'
import { SEARCH_ROUTES } from '../constants/search-routes'
import { useSearchFieldsStore } from '../stores/useSearchFieldsStore'
import type { SearchEntityType, SearchFilter } from '../types/search'
import { FIELDS } from './fixtures/search-fields'

const ALL_READ = ['srm.access', ...['partners', 'contacts', 'campaigns', 'projects', 'tasks', 'notes', 'documents', 'catalogues'].map(r => `srm:${r}.read`)]
const CATALOGUES = { tag: [{ id: 't1', name: 'WASH', code: null }, { id: 't2', name: 'Education', code: null }], country: [{ id: 'c1', name: 'Kenya', code: 'KEN' }] }

const UButton = defineComponent({
  name: 'UButton',
  props: { label: String, disabled: Boolean },
  setup: (p, { attrs }) => () => h('button', { type: 'button', ...attrs, disabled: p.disabled || undefined }, p.label),
})

async function mountPopover(props: { filter?: SearchFilter | null, types?: SearchEntityType[], initialTarget?: 'main' | 'new' | number } = {}) {
  const pinia = createPinia()
  setActivePinia(pinia)
  await useSearchFieldsStore().ensureLoaded()
  const w = mount(SearchAddFilterPopover, { props: { filter: null, types: [], ...props }, global: { plugins: [pinia], stubs: { UButton } } })
  await flushPromises()
  return w
}

type W = Awaited<ReturnType<typeof mountPopover>>
const fieldButton = (w: W, label: string) => w.findAll('[data-testid="add-filter-fields"] button').find(b => b.text().startsWith(label))
const pickField = async (w: W, label: string) => { await fieldButton(w, label)!.trigger('click'); await flushPromises() }
const operators = (w: W) => w.findAll('[data-testid="add-filter-operators"] button').map(b => b.text())
const pickOperator = async (w: W, label: string) => { await w.findAll('[data-testid="add-filter-operators"] button').find(b => b.text() === label)!.trigger('click') }
const tick = async (w: W, label: string) => { await w.findAll('[data-testid="add-filter-values"] label').find(l => l.text().includes(label))!.find('input').setValue(true) }
const addButton = (w: W) => w.find('[data-testid="add-filter-submit"]')
const applied = (w: W) => w.emitted('apply')?.at(-1)?.[0] as SearchFilter | null

beforeEach(() => {
  perms.value = [...ALL_READ]
  getMock.mockReset().mockImplementation((url: string) => {
    if (url === SEARCH_ROUTES.fields) return Promise.resolve(FIELDS)
    if (url === SEARCH_ROUTES.quick) {
      return Promise.resolve({ groups: [{ entityType: 'Partners', count: 1, items: [{ entityType: 'Partners', entityId: 'p1', title: 'Clean Water Initiative', code: null, excerpt: null, status: null, statusDisplayName: null, parent: null, responsible: null, updatedOnUtc: '' }] }], total: 1 })
    }
    return Promise.resolve(CATALOGUES)
  })
})

describe('fields', () => {
  it('groups fields for every record type apart from narrower ones, with their types as a hint', async () => {
    const w = await mountPopover()
    const groups = w.findAll('[data-testid="add-filter-fields"] [role="group"]').map(g => g.attributes('aria-label'))
    expect(groups).toEqual(['Every record type', 'Some record types'])
    const every = w.find('[role="group"][aria-label="Every record type"]').text()
    expect(every).toContain('Tag')
    expect(every).not.toContain('Overdue')
    expect(fieldButton(w, 'Overdue')!.text()).toContain('Tasks')
  })

  it('hides catalogue fields without catalogue read', async () => {
    perms.value = ALL_READ.filter(p => p !== 'srm:catalogues.read')
    const w = await mountPopover()
    expect(fieldButton(w, 'Tag')).toBeUndefined()
    expect(fieldButton(w, 'Country')).toBeUndefined()
    expect(fieldButton(w, 'Status')).toBeDefined()
  })

  it('finds a field by name', async () => {
    const w = await mountPopover()
    await w.find('input[aria-label="Find a field"]').setValue('pri')
    expect(w.findAll('[data-testid="add-filter-fields"] button').map(b => b.find('span').text())).toEqual(['Priority'])
  })
})

describe('conditions', () => {
  it('offers the field\'s operators from the registry', async () => {
    const w = await mountPopover()
    await pickField(w, 'Responsible')
    expect(operators(w)).toEqual(['is any of', 'is none of', 'is empty', 'is set'])
    await pickField(w, 'Due date')
    expect(operators(w)).toEqual(['is between', 'is before', 'is after'])
  })
})

describe('value editors emit the wire shape', () => {
  it('catalogue: ids', async () => {
    const w = await mountPopover()
    await pickField(w, 'Tag')
    await tick(w, 'WASH')
    await tick(w, 'Education')
    await addButton(w).trigger('click')
    expect(applied(w)).toEqual({ match: 'all', conditions: [{ field: 'tag', operator: 'in', values: ['t1', 't2'] }] })
    expect(w.emitted('apply')!.at(-1)![1]).toMatchObject({ t1: 'WASH', t2: 'Education' })
  })

  it('user: me', async () => {
    const w = await mountPopover()
    await pickField(w, 'Responsible')
    await tick(w, 'Me')
    await addButton(w).trigger('click')
    expect(applied(w)?.conditions[0]).toEqual({ field: 'responsible', operator: 'in', values: ['me'] })
  })

  it('no values for "is empty"', async () => {
    const w = await mountPopover()
    await pickField(w, 'Responsible')
    await pickOperator(w, 'is empty')
    expect(addButton(w).attributes('disabled')).toBeUndefined()
    await addButton(w).trigger('click')
    expect(applied(w)?.conditions[0]).toEqual({ field: 'responsible', operator: 'isEmpty', values: [] })
  })

  it('boolean: a JSON boolean', async () => {
    const w = await mountPopover()
    await pickField(w, 'Overdue')
    await w.findAll('[data-testid="add-filter-values"] label').find(l => l.text().includes('No'))!.find('input').setValue(true)
    await addButton(w).trigger('click')
    expect(applied(w)?.conditions[0]).toEqual({ field: 'overdue', operator: 'is', values: [false] })
  })

  it('date between: two days', async () => {
    const w = await mountPopover()
    await pickField(w, 'Due date')
    expect(addButton(w).attributes('disabled')).toBeDefined()
    const days = w.findAll('[data-testid="add-filter-values"] input[type="date"]')
    expect(days).toHaveLength(2)
    await days[0]!.setValue('2026-01-01')
    await days[1]!.setValue('2026-01-31')
    await addButton(w).trigger('click')
    expect(applied(w)?.conditions[0]).toEqual({ field: 'due', operator: 'between', values: ['2026-01-01', '2026-01-31'] })
  })

  it('status: unqualified when the name belongs to one type, Type:Status when several share it', async () => {
    const w = await mountPopover({ types: ['Partners', 'Projects'] })
    await pickField(w, 'Status')
    const labels = w.findAll('[data-testid="add-filter-values"] label').map(l => l.text())
    expect(labels).toEqual(['Draft (Partners)', 'Active', 'Draft (Projects)', 'In Progress'])
    await tick(w, 'Draft (Projects)')
    await tick(w, 'Active')
    await addButton(w).trigger('click')
    expect(applied(w)?.conditions[0]).toEqual({ field: 'status', operator: 'in', values: ['Projects:Draft', 'Active'] })
  })

  it('enum: keys', async () => {
    const w = await mountPopover()
    await pickField(w, 'Priority')
    await tick(w, 'High')
    await addButton(w).trigger('click')
    expect(applied(w)?.conditions[0]).toEqual({ field: 'priority', operator: 'in', values: ['High'] })
  })

  it('entity: searches that type through the quick endpoint, and sends ids', async () => {
    const w = await mountPopover()
    await pickField(w, 'Partner')
    await w.find('input[aria-label="Find a partner"]').setValue('water')
    await new Promise(r => setTimeout(r, 300))
    await flushPromises()
    expect(getMock).toHaveBeenCalledWith(SEARCH_ROUTES.quick, { q: 'water', perType: 10, types: 'Partners' }, { forbidden: 'soft', toast: false })
    await tick(w, 'Clean Water Initiative')
    await addButton(w).trigger('click')
    expect(applied(w)?.conditions[0]).toEqual({ field: 'partner', operator: 'in', values: ['p1'] })
  })
})

describe('add to', () => {
  it('a new group, or an existing one', async () => {
    const filter: SearchFilter = { match: 'all', conditions: [{ group: { match: 'any', conditions: [{ field: 'tag', operator: 'in', values: ['t1'] }] } }] }
    const w = await mountPopover({ filter })
    const options = w.findAll('select[data-testid="add-filter-target"] option').map(o => o.text())
    expect(options).toEqual(['Main filters (all)', 'Group 1 (any)', 'A new group'])
    await pickField(w, 'Responsible')
    await tick(w, 'Me')
    await w.find('select[data-testid="add-filter-target"]').setValue('0')
    await addButton(w).trigger('click')
    expect(applied(w)?.conditions[0]).toEqual({ group: { match: 'any', conditions: [{ field: 'tag', operator: 'in', values: ['t1'] }, { field: 'responsible', operator: 'in', values: ['me'] }] } })
  })

  it('starts at the target it was opened for', async () => {
    const w = await mountPopover({ initialTarget: 'new' })
    expect((w.find('select[data-testid="add-filter-target"]').element as HTMLSelectElement).value).toBe('new')
  })
})

describe('warnings and limits', () => {
  it('warns when a narrow field is added under "all filters"', async () => {
    const w = await mountPopover({ types: ['Partners', 'Tasks'] })
    await pickField(w, 'Overdue')
    expect(w.find('[data-testid="add-filter-warning"]').text()).toContain('Only tasks have overdue')
    await w.find('select[data-testid="add-filter-target"]').setValue('new')
    expect(w.find('[data-testid="add-filter-warning"]').exists()).toBe(false)
  })

  it('does not warn when the field applies to every type in scope', async () => {
    const w = await mountPopover({ types: ['Tasks'] })
    await pickField(w, 'Overdue')
    expect(w.find('[data-testid="add-filter-warning"]').exists()).toBe(false)
  })

  it('disables Add at 20 conditions', async () => {
    const full: SearchFilter = { match: 'all', conditions: Array.from({ length: 20 }, (_, i) => ({ field: 'tag', operator: 'notIn', values: [`t${i}`] })) }
    const w = await mountPopover({ filter: full })
    await pickField(w, 'Responsible')
    await tick(w, 'Me')
    expect(addButton(w).attributes('disabled')).toBeDefined()
    expect(w.text()).toContain('20 filters')
  })

  it('stops ticking at 50 values', async () => {
    const many = Array.from({ length: 51 }, (_, i) => ({ id: `t${i}`, name: `Tag ${i}`, code: null }))
    getMock.mockImplementation((url: string) => Promise.resolve(url === SEARCH_ROUTES.fields ? FIELDS : { tag: many }))
    const w = await mountPopover()
    await pickField(w, 'Tag')
    const boxes = w.findAll<HTMLInputElement>('[data-testid="add-filter-values"] input[type="checkbox"]')
    for (const b of boxes.slice(0, 50)) await b.setValue(true)
    expect(boxes[50]!.attributes('disabled')).toBeDefined()
  })
})
