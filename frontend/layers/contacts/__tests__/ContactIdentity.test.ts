// @vitest-environment nuxt
/**
 * ContactIdentity — who the contact is and what can be done to them: avatar, name, status and
 * type, the role at the partner (the partner a link), and the manager's actions.
 *
 * The partner tab is gone, so unlinking from the partner moves into the identity's More menu.
 * On a phone (`compact`) the identity also carries one large button per way to reach the contact.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { defineComponent } from 'vue'

const canManage = vi.hoisted(() => ({ value: true }))
const confirmMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: async () => ({}) }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => canManage.value, id: { value: 'u1' } }))
mockNuxtImport('useAppConfirm', () => () => ({ require: confirmMock }))
mockNuxtImport('useAppToast', () => () => ({ success: vi.fn(), error: vi.fn() }))

import ContactIdentity from '~~/layers/contacts/components/ContactIdentity.vue'
import { useContactStore } from '~~/layers/contacts/stores/useContactStore'
import type { ContactDetail } from '~~/layers/contacts/types/contact'

function contact(overrides: Partial<ContactDetail> = {}): ContactDetail {
  return {
    id: 'ct1',
    name: 'Rania Haddad',
    jobTitle: 'Programme Manager',
    email: 'rania@alnoor.org',
    phone: '+962 7 9000 0000',
    whatsapp: null,
    emergencyContact: null,
    isActive: true,
    contactType: { id: 'Primary', name: 'Primary', code: null },
    preferredChannel: null,
    partner: { id: 'p1', name: 'Al-Noor Relief Society' },
    city: null,
    country: null,
    languages: [],
    tags: [],
    additionalEmails: [],
    additionalPhones: [],
    createdOnUtc: '2026-01-01T00:00:00Z',
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  } as ContactDetail
}

interface Item { label: string, onSelect: () => void }
const DropdownMenuStub = defineComponent({
  name: 'UDropdownMenu',
  props: { items: { type: Array, default: () => [] } },
  template: '<div data-test="more-menu"><slot /></div>',
})

async function mountIdentity(c: ContactDetail, compact = false) {
  const wrapper = await mountSuspended(ContactIdentity, {
    props: { contact: c, compact },
    global: {
      plugins: [pinia],
      stubs: {
        AppStatusChip: { props: ['label'], template: '<span data-test="chip">{{ label }}</span>' },
        ContactStatusActions: { template: '<button data-test="status-actions" />' },
        UDropdownMenu: DropdownMenuStub,
      },
    },
  })
  const menu = () => wrapper.findComponent(DropdownMenuStub)
  const items = () => (menu().props('items') as (Item | Item[])[]).flat()
  return { wrapper, menu, items }
}

let pinia = createPinia()
beforeEach(() => {
  pinia = createPinia()
  setActivePinia(pinia)
  canManage.value = true
  confirmMock.mockReset()
})

describe('ContactIdentity', () => {
  it('names the contact with initials, status and type', async () => {
    const { wrapper } = await mountIdentity(contact())
    expect(wrapper.find('h2').text()).toBe('Rania Haddad')
    expect(wrapper.text()).toContain('RH')
    expect(wrapper.findAll('[data-test="chip"]').map((c) => c.text())).toEqual(['Active', 'Primary'])
  })

  it('links the role to the partner', async () => {
    const { wrapper } = await mountIdentity(contact())
    expect(wrapper.find('[data-test="contact-subtitle"]').text()).toContain('Programme Manager at Al-Noor Relief Society')
    expect(wrapper.find('a[href="/partners/p1"]').exists()).toBe(true)
  })

  it('says an inactive contact is inactive', async () => {
    const { wrapper } = await mountIdentity(contact({ isActive: false }))
    expect(wrapper.find('[data-test="inactive-banner"]').text()).toContain('inactive')
    expect(wrapper.findAll('[data-test="chip"]')[0]!.text()).toBe('Inactive')
  })

  it('gives a manager Edit, the status action and a More menu', async () => {
    const { wrapper, menu } = await mountIdentity(contact())
    expect(wrapper.find('a[href="/contacts/ct1/edit"]').exists()).toBe(true)
    expect(wrapper.find('[data-test="status-actions"]').exists()).toBe(true)
    expect(menu().exists()).toBe(true)
  })

  it('gives a reader no actions', async () => {
    canManage.value = false
    const { wrapper, menu } = await mountIdentity(contact())
    expect(wrapper.find('a[href="/contacts/ct1/edit"]').exists()).toBe(false)
    expect(wrapper.find('[data-test="status-actions"]').exists()).toBe(false)
    expect(menu().exists()).toBe(false)
  })
})

describe('ContactIdentity unlinks from the partner', () => {
  it('offers Unlink from partner while the contact has one', async () => {
    const { items } = await mountIdentity(contact())
    expect(items().map((i) => i.label)).toContain('Unlink from partner')
  })

  it('offers no menu when there is no partner to unlink', async () => {
    const { menu } = await mountIdentity(contact({ partner: null }))
    expect(menu().exists()).toBe(false)
  })

  it('asks first, then unlinks', async () => {
    const unlink = vi.spyOn(useContactStore(), 'unlinkFromPartner').mockResolvedValue({ isSuccess: true } as never)
    const { items } = await mountIdentity(contact())

    items().find((i) => i.label === 'Unlink from partner')!.onSelect()
    expect(unlink).not.toHaveBeenCalled()
    expect(confirmMock).toHaveBeenCalledOnce()

    confirmMock.mock.calls[0]![0].accept()
    await flushPromises()
    expect(unlink).toHaveBeenCalledWith('ct1')
  })
})

describe('ContactIdentity on a phone', () => {
  it('reaches the contact through one large button per channel', async () => {
    const { wrapper } = await mountIdentity(contact({ whatsapp: '+962 7 9111 1111' }), true)
    const quick = wrapper.find('[data-test="quick-reach"]')
    expect(quick.find('a[href="mailto:rania@alnoor.org"]').exists()).toBe(true)
    expect(quick.find('a[href="tel:+962790000000"]').exists()).toBe(true)
    expect(quick.find('a[href="https://wa.me/962791111111"]').exists()).toBe(true)
  })

  it('disables a channel that is not on file', async () => {
    const { wrapper } = await mountIdentity(contact(), true)
    const wa = wrapper.find('[data-test="quick-reach"] [data-channel="whatsapp"]')
    expect(wa.attributes('href')).toBeUndefined()
    expect(wa.attributes('disabled')).toBeDefined()
  })

  it('shows no quick reach on a desktop, where the rail lists the channels', async () => {
    const { wrapper } = await mountIdentity(contact())
    expect(wrapper.find('[data-test="quick-reach"]').exists()).toBe(false)
  })
})
