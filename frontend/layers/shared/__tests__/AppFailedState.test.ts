// @vitest-environment nuxt
/**
 * AppFailedState — the one shape every "the read did not come back" branch
 * prints: an alert statement with a retry. It exists so a failed list is never
 * rendered in the empty state's shape, which would make a claim ("there is
 * nothing") that nobody established.
 */
import { describe, expect, it } from 'vitest'
import { h } from 'vue'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'
import AppFailedState from '~~/layers/shared/components/AppFailedState.vue'

// See UserMenu.test.ts: the identity layer's route middleware hangs on the real useAuth().
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

describe('AppFailedState', () => {
  it('prints an alert statement with its title and reason', async () => {
    const w = await mountSuspended(AppFailedState, {
      props: { title: 'Tasks could not be loaded', subtitle: 'The request did not complete.' },
    })
    expect(w.text()).toContain('Tasks could not be loaded')
    expect(w.text()).toContain('The request did not complete.')
    expect(w.find('.ledger-bar-alert').exists()).toBe(true)
  })

  it('offers a retry that emits `retry`', async () => {
    const w = await mountSuspended(AppFailedState, { props: { title: 'X could not be loaded' } })
    const button = w.findAll('button').find(b => b.text() === 'Try again')
    expect(button).toBeDefined()
    await button!.trigger('click')
    expect(w.emitted('retry')).toHaveLength(1)
  })

  it('lets the caller replace the action', async () => {
    const w = await mountSuspended(AppFailedState, {
      props: { title: 'X could not be loaded' },
      slots: { action: () => h('button', 'Reload page') },
    })
    expect(w.findAll('button').map(b => b.text())).toEqual(['Reload page'])
  })

  it('sets tighter when compact', async () => {
    const w = await mountSuspended(AppFailedState, { props: { title: 'X', compact: true } })
    expect(w.classes()).toContain('py-2.5')
  })

  it('announces itself as a status, so a screen reader hears the failure arrive', async () => {
    const w = await mountSuspended(AppFailedState, { props: { title: 'X could not be loaded' } })
    expect(w.find('[role="status"]').exists()).toBe(true)
    expect(w.find('[role="status"]').text()).toContain('X could not be loaded')
  })
})
