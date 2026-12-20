import { describe, expect, it } from 'vitest'
import { dueGroup, dueLabel, groupByDue } from '~~/layers/tasks/constants/task-due-groups'

// Monday 23 Nov 2026, 10:00 local. Local times throughout: the buckets are the viewer's calendar.
const now = new Date(2026, 10, 23, 10, 0)
const at = (day: number, hour = 12, minute = 0) => new Date(2026, 10, day, hour, minute).toISOString()

function task(id: string, dueAt: string, isOverdue = false) {
  return { id, dueAt, isOverdue }
}

describe('dueGroup', () => {
  it('puts a task the server calls overdue in Overdue, whatever its date', () => {
    expect(dueGroup(task('a', at(21), true), now)).toBe('overdue')
    expect(dueGroup(task('b', at(23, 18), true), now)).toBe('overdue')
  })

  it('does not recompute overdue from a past dueAt', () => {
    expect(dueGroup(task('a', at(20)), now)).toBe('today')
  })

  it('puts a task due on today’s date in Today, even if its time has passed', () => {
    expect(dueGroup(task('a', at(23, 18)), now)).toBe('today')
    expect(dueGroup(task('b', at(23, 9)), now)).toBe('today')
  })

  it('puts tomorrow up to the end of Sunday in This week', () => {
    expect(dueGroup(task('a', at(24)), now)).toBe('week')
    expect(dueGroup(task('b', at(29, 23, 59)), now)).toBe('week')
  })

  it('puts Monday of next week and later in Later', () => {
    expect(dueGroup(task('a', at(30, 0, 0)), now)).toBe('later')
  })

  it('has no This week left on a Sunday', () => {
    const sunday = new Date(2026, 10, 29, 10, 0)
    expect(dueGroup(task('a', at(30)), sunday)).toBe('later')
  })
})

describe('groupByDue', () => {
  it('keeps the list order, labels each group and leaves empty ones out', () => {
    const groups = groupByDue([task('late', at(21), true), task('later', at(30)), task('today', at(23, 17))], now)

    expect(groups.map((g) => g.key)).toEqual(['overdue', 'today', 'later'])
    expect(groups.map((g) => g.label)).toEqual(['Overdue', 'Today', 'Later'])
    expect(groups.map((g) => g.items.map((i) => i.id))).toEqual([['late'], ['today'], ['later']])
  })
})

describe('dueLabel', () => {
  it('shows the 24-hour time for Today, weekday and day for This week, day and month otherwise', () => {
    expect(dueLabel(at(23, 17), 'today')).toBe('17:00')
    expect(dueLabel(at(25), 'week')).toBe('Wed 25')
    expect(dueLabel(at(21), 'overdue')).toBe('21 Nov')
    expect(dueLabel(at(34), 'later')).toBe('04 Dec')
  })
})
