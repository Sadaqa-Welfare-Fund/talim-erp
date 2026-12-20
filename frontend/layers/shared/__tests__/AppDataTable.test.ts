// @vitest-environment nuxt
import { describe, expect, it } from 'vitest'
import { h } from 'vue'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'
import AppDataTable from '~~/layers/shared/components/AppDataTable.vue'

// The identity layer's `auth.global` route middleware runs on every mounted
// route and, unmocked, calls the real `useAuth()` — which in this
// nuxt-environment sandbox never settles, hanging the whole file's `beforeAll`
// (see UserMenu.test.ts for the same fix). AppDataTable has nothing to do with
// auth; this just clears the runway so its own tests can mount at all.
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

type Row = { id: string, name: string }
const rows: Row[] = Array.from({ length: 3 }, (_, i) => ({ id: `r${i}`, name: `Row ${i}` }))
const columns = [{ key: 'name', header: 'Name' }]

describe('AppDataTable', () => {
  it('renders one row per item with the header text', async () => {
    const w = await mountSuspended(AppDataTable, { props: { value: rows, columns, dataKey: 'id' } })
    expect(w.findAll('tbody tr')).toHaveLength(3)
    expect(w.find('thead').text()).toContain('Name')
  })

  it('hands the cell slot the plain row, not the TanStack wrapper', async () => {
    const w = await mountSuspended(AppDataTable, {
      props: { value: rows, columns },
      slots: { 'name-cell': ({ row }: { row: Row }) => `<${row.id}>` },
    })
    expect(w.find('tbody').text()).toContain('<r0>')
  })

  it('renders the #empty slot when there are no rows', async () => {
    const w = await mountSuspended(AppDataTable, {
      props: { value: [], columns },
      slots: { empty: () => 'Nothing to see' },
    })
    expect(w.text()).toContain('Nothing to see')
  })

  it('applies rowClass per row', async () => {
    // `AppDataTable` is a generic SFC (`generic="T extends object"`); `T` is
    // inferred from template usage, not from a `props:` object handed to
    // `mountSuspended`, so it defaults to `object` here and `rowClass` must
    // accept that — hence the inline cast rather than a `Row`-typed param.
    const w = await mountSuspended(AppDataTable, {
      props: { value: rows, columns, rowClass: (r: object) => ((r as Row).id === 'r1' ? 'opacity-55' : undefined) },
    })
    const trs = w.findAll('tbody tr')
    expect(trs[1]!.classes()).toContain('opacity-55')
    expect(trs[0]!.classes()).not.toContain('opacity-55')
  })

  it('hides the pager unless paginator is set', async () => {
    const w = await mountSuspended(AppDataTable, { props: { value: rows, columns, lazy: true, totalRecords: 30, rows: 10 } })
    expect(w.find('[data-test="app-data-table-pager"]').exists()).toBe(false)
  })

  it('emits a PrimeVue-shaped page event from the pager (lazy)', async () => {
    const w = await mountSuspended(AppDataTable, {
      props: { value: rows, columns, lazy: true, paginator: true, totalRecords: 30, rows: 10 },
    })
    await w.find('[data-test="app-data-table-pager"] button[aria-label="Page 2"]').trigger('click')
    expect(w.emitted('page')?.[0]).toEqual([{ first: 10, rows: 10, page: 1, pageCount: 3 }])
  })

  it('restarts at the first page when the page size changes', async () => {
    const w = await mountSuspended(AppDataTable, {
      props: { value: rows, columns, lazy: true, paginator: true, totalRecords: 30, rows: 10, rowsPerPageOptions: [10, 25] },
    })
    await w.find('[data-test="app-data-table-rows"]').setValue('25')
    expect(w.emitted('page')?.at(-1)).toEqual([{ first: 0, rows: 25, page: 0, pageCount: 2 }])
  })

  // UTable makes a clickable row a focusable role="button" but gives it no key
  // handler, so keyboard users could reach a row and not open it.
  it.each(['Enter', ' '])('%j on a focused row emits row-click with that row', async (key) => {
    const w = await mountSuspended(AppDataTable, { props: { value: rows, columns, rowHover: true } })
    const tr = w.findAll('tbody tr')[1]!
    expect(tr.attributes('role')).toBe('button')
    await tr.trigger('keydown', { key })
    expect(w.emitted('row-click')).toHaveLength(1)
    expect(w.emitted('row-click')?.[0]?.[0]).toMatchObject({ data: rows[1] })
  })

  it('a key pressed inside a cell control does not emit row-click', async () => {
    const w = await mountSuspended(AppDataTable, {
      props: { value: rows, columns, rowHover: true },
      slots: { 'name-cell': () => h('button', { 'data-test': 'inner' }, 'x') },
    })
    await w.findAll('[data-test="inner"]')[0]!.trigger('keydown', { key: 'Enter' })
    expect(w.emitted('row-click')).toBeUndefined()
  })

  it.each([
    ['button', () => h('button', { 'data-test': 'inner' }, 'x')],
    ['link', () => h('a', { 'data-test': 'inner', href: 'mailto:a@b.c' }, h('span', 'x'))],
  ])('a click on a %s inside a cell does not emit row-click', async (_kind, inner) => {
    // The control does its own thing — mail, copy, open a dialog. The row
    // opening the record on top of that would navigate away mid-action.
    const w = await mountSuspended(AppDataTable, {
      props: { value: rows, columns, rowHover: true },
      slots: { 'name-cell': inner },
    })
    const target = w.findAll('[data-test="inner"]')[0]!
    await (target.find('span').exists() ? target.find('span') : target).trigger('click')
    expect(w.emitted('row-click')).toBeUndefined()
  })

  it('emits row-click with the row data when rowHover is on', async () => {
    const w = await mountSuspended(AppDataTable, { props: { value: rows, columns, rowHover: true } })
    await w.findAll('tbody tr')[2]!.trigger('click')
    expect(w.emitted('row-click')?.[0]?.[0]).toMatchObject({ data: rows[2] })
  })

  it('emits a clamped page event when the current page no longer exists', async () => {
    // A lazy table's `value` stays the OLD page's rows until the caller
    // refetches — PrimeVue's own Paginator, on losing its current page,
    // clamps AND emits so the caller knows to go fetch page 1; a silent
    // clamp would leave the pager showing "page 1" while the table still
    // renders whatever page 2's rows used to be.
    const w = await mountSuspended(AppDataTable, {
      props: { value: rows, columns, lazy: true, paginator: true, totalRecords: 30, rows: 10 },
    })
    await w.find('[data-test="app-data-table-pager"] button[aria-label="Page 2"]').trigger('click')
    expect(w.emitted('page')?.[0]).toEqual([{ first: 10, rows: 10, page: 1, pageCount: 3 }])

    await w.setProps({ totalRecords: 5 })
    expect(w.emitted('page')?.at(-1)).toEqual([{ first: 0, rows: 10, page: 0, pageCount: 1 }])
  })
})
