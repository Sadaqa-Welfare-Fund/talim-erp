import { TASK_PAGES } from '~~/layers/tasks/constants/task-routes'

/**
 * `/tasks/{id}` is kept as an ADDRESS, not a page: a task opens on /tasks,
 * selected (`?task={id}`). Notifications, old bookmarks and pasted links still
 * point here, so the caller is sent on, replacing this history entry. Middleware
 * rather than page setup, so nothing renders first. Runs AFTER the read guard
 * in the page's middleware list, which turns away a caller who cannot read tasks.
 */
export default defineNuxtRouteMiddleware((to) =>
  navigateTo(TASK_PAGES.selected(String(to.params.id)), { replace: true }),
)
