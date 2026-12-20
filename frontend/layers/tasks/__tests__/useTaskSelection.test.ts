import { describe, expect, it, vi } from 'vitest'
import { nextTick, ref } from 'vue'
import { useTaskSelection } from '~~/layers/tasks/composables/useTaskSelection'

const rows = (...ids: string[]) => ids.map((id) => ({ id }))

function setup() {
  const items = ref<{ id: string }[]>([])
  const write = vi.fn()
  const sel = useTaskSelection({ items, write })
  return { items, write, sel }
}

describe('useTaskSelection', () => {
  it('selects the first row once a page arrives, and writes it to the URL', async () => {
    const { items, write, sel } = setup()

    items.value = rows('a', 'b')
    await nextTick()

    expect(sel.selectedId.value).toBe('a')
    expect(write).toHaveBeenLastCalledWith('a')
  })

  it('keeps the selection across a re-read while the task is still listed', async () => {
    const { items, sel } = setup()
    items.value = rows('a', 'b')
    await nextTick()
    sel.select('b')

    items.value = rows('a', 'b', 'c')
    await nextTick()

    expect(sel.selectedId.value).toBe('b')
  })

  it('selects nothing on an empty page', async () => {
    const { items, write, sel } = setup()
    items.value = rows('a')
    await nextTick()

    items.value = []
    await nextTick()

    expect(sel.selectedId.value).toBeNull()
    expect(write).toHaveBeenLastCalledWith(null)
  })

  it('keeps a linked task open while it is not on the page, until another row is picked', async () => {
    const { items, sel } = setup()
    sel.openLinked('x')

    items.value = rows('a', 'b')
    await nextTick()
    expect(sel.selectedId.value).toBe('x')

    sel.select('a')
    items.value = rows('b')
    await nextTick()
    expect(sel.selectedId.value).toBe('b')
  })

  it('hands the selection to the row now at its place after an action takes the task off the list', async () => {
    const { items, sel } = setup()
    items.value = rows('a', 'b', 'c')
    await nextTick()
    sel.select('b')

    sel.beforeRefresh()
    items.value = rows('a', 'c')
    await nextTick()

    expect(sel.selectedId.value).toBe('c')
  })

  it('clamps to the last row when the acted-on task was the last one', async () => {
    const { items, sel } = setup()
    items.value = rows('a', 'b')
    await nextTick()
    sel.select('b')

    sel.beforeRefresh()
    items.value = rows('a')
    await nextTick()

    expect(sel.selectedId.value).toBe('a')
  })

  it('drops a missing linked task and falls back to the first row', async () => {
    const { items, sel } = setup()
    sel.openLinked('gone')
    items.value = rows('a', 'b')
    await nextTick()

    sel.dropMissing()

    expect(sel.selectedId.value).toBe('a')
  })
})
