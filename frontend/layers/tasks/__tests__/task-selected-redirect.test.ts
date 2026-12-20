import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'

const navigateToMock = vi.hoisted(() => vi.fn())
mockNuxtImport('navigateTo', () => navigateToMock)

import redirect from '~~/layers/tasks/middleware/task-selected-redirect'

const to = (id: string) => ({ params: { id }, path: `/tasks/${id}`, fullPath: `/tasks/${id}` }) as never

beforeEach(() => navigateToMock.mockReset())

describe('task-selected-redirect', () => {
  it('sends /tasks/{id} to the tasks screen with the task selected, replacing the entry', () => {
    redirect(to('t1'), to('t1'))

    expect(navigateToMock).toHaveBeenCalledWith('/tasks?task=t1', { replace: true })
  })
})
