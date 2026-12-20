// @vitest-environment nuxt
/**
 * The contact detail tabs hold the WORK done with the contact — Tasks, Notes, Documents, Audit
 * trail. The facts moved out: Overview repeated the header and Partner was one link, so both are
 * gone. On a phone (`profile`) the facts come back as a Profile tab, opened first.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { defineComponent } from 'vue'

const granted = vi.hoisted(() => ({ perms: new Set<string>() }))
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: async () => ({}) }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: (p: string) => granted.perms.has(p), id: { value: 'u1' } }))

import ContactDetailTabs from '~~/layers/contacts/components/ContactDetailTabs.vue'
import type { ContactDetail } from '~~/layers/contacts/types/contact'

const ALL = ['srm:tasks.read', 'srm:notes.read', 'srm:documents.read', 'srm:contacts.manage']

const contact = { id: 'ct1', name: 'Rania Haddad', isActive: true } as ContactDetail

const TabsStub = defineComponent({
  name: 'UTabs',
  props: { items: { type: Array, default: () => [] }, defaultValue: { type: String, default: undefined } },
  template: '<div />',
})

async function mountTabs(profile = false) {
  const w = await mountSuspended(ContactDetailTabs, { props: { contact, profile }, global: { stubs: { UTabs: TabsStub } } })
  const tabs = w.findComponent(TabsStub)
  return {
    values: () => (tabs.props('items') as { value: string }[]).map((i) => i.value),
    opened: () => tabs.props('defaultValue'),
  }
}

beforeEach(() => {
  granted.perms = new Set(ALL)
})

describe('ContactDetailTabs', () => {
  it('holds the work done with the contact, not its facts', async () => {
    expect((await mountTabs()).values()).toEqual(['tasks', 'notes', 'documents', 'audit'])
  })

  it('opens on the first tab the reader can see', async () => {
    expect((await mountTabs()).opened()).toBe('tasks')
    granted.perms = new Set(['srm:notes.read'])
    expect((await mountTabs()).opened()).toBe('notes')
  })

  it('leads with a Profile tab on a phone, and opens on it', async () => {
    const t = await mountTabs(true)
    expect(t.values()).toEqual(['profile', 'tasks', 'notes', 'documents', 'audit'])
    expect(t.opened()).toBe('profile')
  })
})
