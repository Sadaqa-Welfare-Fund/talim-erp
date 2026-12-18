import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'

/**
 * An overdue due date is painted in the error ink, and its calendar icon goes
 * with it — the icon inherits the cell's colour when overdue and only falls
 * back to the muted grey when the task is on time.
 */
const root = join(__dirname, '..', '..')
// The tasks screen is not a table any more: `TaskList` inks the due text
// itself and carries no calendar icon. The panels are still tables.
const FILES = [
  'layers/tasks/components/PartnerTasksPanel.vue',
  'layers/tasks/components/CampaignTasksPanel.vue',
  'layers/tasks/components/ContactTasksPanel.vue',
  'layers/tasks/components/ProjectTasksPanel.vue',
]

describe('overdue due-date icon', () => {
  it.each(FILES)('%s colours the calendar icon with the overdue date', (file) => {
    const src = readFileSync(join(root, file), 'utf8')
    const cell = src.match(/<template #due-cell[\s\S]*?<\/template>/)?.[0] ?? ''
    const icon = cell.match(/<UIcon name="i-lucide-calendar"[^>]*\/>/)?.[0] ?? ''
    expect(icon).not.toBe('')
    expect(icon).not.toMatch(/(?<!:)\bclass="[^"]*text-surface-400/)
    expect(icon).toMatch(/:class="data\.isOverdue \? undefined : 'text-surface-400'"/)
  })
})
