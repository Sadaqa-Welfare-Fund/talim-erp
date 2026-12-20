// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { defineComponent } from 'vue'

// See UserMenu.test.ts: the identity layer's route middleware hangs on the real useAuth().
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const perms = vi.hoisted(() => ({ value: [] as string[] }))
mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: (p: string) => perms.value.includes(p),
}))

const toast = vi.hoisted(() => ({ success: vi.fn(), error: vi.fn() }))
mockNuxtImport('useAppToast', () => () => toast)

const addBankAccount = vi.hoisted(() => vi.fn())
vi.mock('~~/layers/partners/stores/usePartnerStore', () => ({
  usePartnerStore: () => ({ addBankAccount }),
}))

import PartnerBankAccountsPanel from '~~/layers/partners/components/PartnerBankAccountsPanel.vue'
import { needsBankAccount } from '~~/layers/partners/constants/partner-status'

// The dialog has its own tests; here only what the panel hands it and takes back.
const DialogStub = defineComponent({
  name: 'PartnerBankAccountDialog',
  props: { visible: Boolean, account: { type: Object, default: null } },
  emits: ['update:visible', 'save'],
  template: '<div data-stub="bank-dialog" />',
})

const mountPanel = ({ accounts, needsAccount }: { accounts: unknown[], needsAccount?: boolean }) =>
  mountSuspended(PartnerBankAccountsPanel, {
    props: { partner: { id: 'p1', name: 'Crescent', bankAccounts: accounts }, needsAccount } as never,
    global: { plugins: [createPinia()], stubs: { PartnerBankAccountDialog: DialogStub } },
  })

const newAccount = {
  accountNo: '0123456789',
  accountName: 'Main Operations',
  bankName: 'KCB',
  branch: null,
  address: null,
  swiftCode: null,
  iban: null,
  currency: 'KES',
  isOfficial: false,
}

beforeEach(() => {
  setActivePinia(createPinia())
  perms.value = ['srm:partners.read', 'srm:partners.manage']
  addBankAccount.mockReset()
  toast.success.mockReset()
})

describe('needsBankAccount', () => {
  const p = (o: Record<string, unknown> = {}) =>
    ({ status: { id: 'Active' }, approvedForNewProjects: true, bankAccounts: [], ...o }) as never

  it('is true for an active, approved partner with no account', () => {
    expect(needsBankAccount(p())).toBe(true)
  })

  it('is false once an account is on file, or before activation or approval', () => {
    expect(needsBankAccount(p({ bankAccounts: [{}] }))).toBe(false)
    expect(needsBankAccount(p({ status: { id: 'Draft' } }))).toBe(false)
    expect(needsBankAccount(p({ approvedForNewProjects: false }))).toBe(false)
  })
})

describe('PartnerBankAccountsPanel missing-account alert', () => {
  it('tells a manager why it matters and where to add one', async () => {
    const el = (await mountPanel({ accounts: [], needsAccount: true })).find('[data-todo="bank"]')

    expect(el.exists()).toBe(true)
    expect(el.text()).toContain('no account to send payments to')
    expect(el.text()).toContain('Add one with Add bank account.')
  })

  it('points a reader at who can add one', async () => {
    perms.value = ['srm:partners.read']
    const el = (await mountPanel({ accounts: [], needsAccount: true })).find('[data-todo="bank"]')

    expect(el.text()).toContain('A partner manager can add one.')
  })

  it('keeps the plain empty state when no account is expected yet', async () => {
    const wrapper = await mountPanel({ accounts: [], needsAccount: false })

    expect(wrapper.find('[data-todo="bank"]').exists()).toBe(false)
    expect(wrapper.text()).toContain('No bank accounts')
  })
})

describe('PartnerBankAccountsPanel add bank account', () => {
  const addButton = (w: Awaited<ReturnType<typeof mountPanel>>) =>
    w.findAll('button').find((b) => b.text() === 'Add bank account')

  it.each([
    ['with accounts on file', { accounts: [newAccount] }],
    ['when one is missing', { accounts: [], needsAccount: true }],
    ['when none is expected yet', { accounts: [] }],
  ])('offers a manager the button %s', async (_label, props) => {
    expect(addButton(await mountPanel(props))).toBeDefined()
  })

  it('offers a reader no button', async () => {
    perms.value = ['srm:partners.read']
    expect(addButton(await mountPanel({ accounts: [] }))).toBeUndefined()
  })

  it('opens the dialog blank', async () => {
    const w = await mountPanel({ accounts: [] })
    await addButton(w)!.trigger('click')

    const dialog = w.findComponent(DialogStub)
    expect(dialog.props('visible')).toBe(true)
    expect(dialog.props('account')).toBeNull()
  })

  it('saves the account against the partner and confirms it', async () => {
    addBankAccount.mockResolvedValue({ isSuccess: true })
    const w = await mountPanel({ accounts: [] })

    w.findComponent(DialogStub).vm.$emit('save', newAccount)
    await flushPromises()

    expect(addBankAccount).toHaveBeenCalledWith('p1', newAccount)
    expect(toast.success).toHaveBeenCalledWith('Bank account added', 'Crescent')
  })

  it('reopens the dialog with what was typed when the save fails', async () => {
    addBankAccount.mockResolvedValue({ isSuccess: false })
    const w = await mountPanel({ accounts: [] })

    w.findComponent(DialogStub).vm.$emit('save', newAccount)
    await flushPromises()

    const dialog = w.findComponent(DialogStub)
    expect(toast.success).not.toHaveBeenCalled()
    expect(dialog.props('visible')).toBe(true)
    expect(dialog.props('account')).toEqual(newAccount)
  })
})
