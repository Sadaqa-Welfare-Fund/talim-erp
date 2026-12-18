import { ref, watch, type Ref } from 'vue'

/**
 * Which task the /tasks pane shows — the queue's cursor.
 *
 * Every read of the list keeps the selection while the task is listed; else the
 * first row takes it. Two exceptions:
 *
 *   - A task a LINK named (`?task=`) stays open while it is not on the listed
 *     page — the pane reads it by id — until another row is picked.
 *   - After an action (`beforeRefresh`), the row now at the selected task's
 *     place takes over, clamped to the last row. A task completed under "Open"
 *     leaves the list, and the next one in the queue is what staff work on.
 *
 * `write` puts the selection in the URL; the page does that with `replace`, so
 * walking the queue does not fill the history.
 */
export function useTaskSelection(opts: { items: Ref<{ id: string }[]>, write: (id: string | null) => void }) {
  const selectedId = ref<string | null>(null)
  const linkedId = ref<string | null>(null)
  let refreshIndex: number | null = null

  function reconcile(index = 0) {
    const items = opts.items.value
    const id = selectedId.value
    if (!(id && (id === linkedId.value || items.some((i) => i.id === id)))) {
      selectedId.value = items.length ? items[Math.min(index, items.length - 1)]!.id : null
    }
    opts.write(selectedId.value)
  }

  function select(id: string) {
    if (id !== linkedId.value) linkedId.value = null
    selectedId.value = id
    opts.write(id)
  }

  function openLinked(id: string) {
    linkedId.value = id
    select(id)
  }

  /** Call before re-reading the list after an action on the selected task. */
  function beforeRefresh() {
    const index = opts.items.value.findIndex((i) => i.id === selectedId.value)
    refreshIndex = Math.max(index, 0)
  }

  /** The selected task does not exist (a stale link): fall back to the first row. */
  function dropMissing() {
    linkedId.value = null
    selectedId.value = null
    reconcile()
  }

  watch(opts.items, () => {
    const index = refreshIndex ?? 0
    refreshIndex = null
    reconcile(index)
  })

  return { selectedId, select, openLinked, beforeRefresh, dropMissing }
}
