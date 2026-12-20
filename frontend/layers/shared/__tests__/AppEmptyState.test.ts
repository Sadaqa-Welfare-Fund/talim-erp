// @vitest-environment nuxt
/**
 * AppEmptyState prints as a Ledger statement: a left-aligned line of plain
 * record with a rule mark, not a centred icon tile. Its props and `action`
 * slot are the call-site API ~60 files already use, so they stay.
 */
import { describe, expect, it } from 'vitest'
import { h } from 'vue'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'
import AppEmptyState from '~~/layers/shared/components/AppEmptyState.vue'

// See UserMenu.test.ts: the identity layer's route middleware hangs on the real useAuth().
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

describe('AppEmptyState', () => {
  it('is a left-aligned statement with no icon tile', async () => {
    const w = await mountSuspended(AppEmptyState, {
      props: { title: 'No tasks yet', subtitle: 'Create one.', icon: 'i-lucide-list' },
    })
    expect(w.text()).toContain('No tasks yet')
    expect(w.text()).toContain('Create one.')
    expect(w.find('[data-slot="icon"], .iconify').exists()).toBe(false)
    expect(w.html()).not.toMatch(/text-center|items-center justify-center/)
  })

  it('prints a title alone without an empty body line', async () => {
    const w = await mountSuspended(AppEmptyState, { props: { title: 'Nothing on this day' } })
    expect(w.text()).toBe('Nothing on this day')
    expect(w.findAll('p')).toHaveLength(0)
  })

  it('keeps the action slot', async () => {
    const w = await mountSuspended(AppEmptyState, {
      props: { title: 'No partners yet' },
      slots: { action: () => h('button', 'Add partner') },
    })
    expect(w.find('button').text()).toBe('Add partner')
  })

  it('renders default-slot content as the action too', async () => {
    // /notifications passed its retry button in the default slot, which this
    // component never rendered — the button silently vanished. Default-slot
    // content now lands where `#action` does.
    const w = await mountSuspended(AppEmptyState, {
      props: { title: 'Nothing here' },
      slots: { default: () => h('button', 'Try Again') },
    })
    expect(w.find('button').text()).toBe('Try Again')
  })

  it('sets tighter when compact', async () => {
    const roomy = await mountSuspended(AppEmptyState, { props: { title: 'A' } })
    const compact = await mountSuspended(AppEmptyState, { props: { title: 'A', compact: true } })
    expect(compact.html()).not.toBe(roomy.html())
    expect(compact.classes()).toContain('py-2.5')
  })
})
