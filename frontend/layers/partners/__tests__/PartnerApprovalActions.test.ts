// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// The identity layer's `auth.global` route middleware runs on every mounted
// route and, unmocked, calls the real `useAuth()` — which in this
// nuxt-environment sandbox never settles, hanging the whole file's
// `beforeAll` (see UserMenu.test.ts for the same fix). This component has
// nothing to do with auth; this just clears the runway so its own tests can
// mount at all.
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

const perms = vi.hoisted(() => ({ value: ['srm:partners.manage'] as string[] }))
const successToast = vi.hoisted(() => vi.fn())

mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: (p: string) => perms.value.includes(p),
}))
mockNuxtImport('useApi', () => () => ({ get: vi.fn(), post: vi.fn(), put: vi.fn() }))
mockNuxtImport('useAppToast', () => () => ({
  success: successToast,
  error: vi.fn(),
  info: vi.fn(),
  warn: vi.fn(),
}))

import PartnerApprovalActions from '~~/layers/partners/components/PartnerApprovalActions.vue'
import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import type { PartnerDetail } from '~~/layers/partners/types/partner'

/**
 * The real UPopover runs here: the rules under test are all about WHEN the
 * panel opens, what the field holds when it does, and whether it closes — and
 * that is the popover's `open` state, which only the real one owns. Its panel
 * is portalled, so it is looked up in `document.body`, not in the wrapper.
 */
const panel = () => document.body.querySelector<HTMLTextAreaElement>('#approval-reason')
const panelButtons = () => [...document.body.querySelectorAll<HTMLButtonElement>('[data-slot="content"] button')]

function partner(overrides: Record<string, unknown> = {}): PartnerDetail {
  return {
    id: 'p1',
    name: 'Crescent Relief Foundation',
    approvedForNewProjects: false,
    approvedBy: null,
    approvedOnUtc: null,
    approvalReason: null,
    ...overrides,
  } as unknown as PartnerDetail
}

async function mountActions(p: PartnerDetail = partner()) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const store = usePartnerStore()
  const setApproval = vi.spyOn(store, 'setApproval').mockResolvedValue({ isSuccess: true, data: p })
  const changeStatus = vi.spyOn(store, 'changeStatus').mockResolvedValue({ isSuccess: true, data: p })
  const wrapper = await mountSuspended(PartnerApprovalActions, {
    props: { partner: p },
    global: { plugins: [pinia] },
    attachTo: document.body,
  })
  return { wrapper, setApproval, changeStatus }
}

/** Opens the panel and returns its submit button (the last one in it). */
async function openPanel(wrapper: Awaited<ReturnType<typeof mountActions>>['wrapper']) {
  await wrapper.find('button').trigger('click')
  await flushPromises()
  const buttons = panelButtons()
  return buttons[buttons.length - 1]!
}

async function click(el: HTMLElement) {
  el.click()
  await flushPromises()
}

/** Types into the panel's reason field the way a user would. */
async function type(value: string) {
  const field = panel()!
  field.value = value
  field.dispatchEvent(new Event('input'))
  await flushPromises()
}

beforeEach(() => {
  perms.value = ['srm:partners.manage']
  successToast.mockReset()
  document.body.innerHTML = ''
})

describe('PartnerApprovalActions', () => {
  it('offers nothing to a reader', async () => {
    perms.value = ['srm:partners.read']

    expect((await mountActions()).wrapper.find('button').exists()).toBe(false)
  })

  it('offers the approval while the partner is unapproved', async () => {
    const { wrapper } = await mountActions()

    // One action, derived from the value itself — there is nothing to choose.
    expect(wrapper.find('button').text()).toContain('Approve for projects')
  })

  it('offers the revocation once approved', async () => {
    const { wrapper } = await mountActions(partner({ approvedForNewProjects: true }))

    const trigger = wrapper.find('button')
    expect(trigger.text()).toContain('Revoke approval')
    // The destructive colour is what separates the two states at a glance;
    // the label alone would read the same at the edge of vision.
    expect(trigger.classes().join(' ')).toContain('error')
  })

  it('sends nothing on the trigger click alone', async () => {
    const { wrapper, setApproval } = await mountActions()

    await wrapper.find('button').trigger('click')
    await flushPromises()

    // The trigger opens the reason panel. Approval flips back on a second
    // click, so it asks no confirmation — but it still does not fire from the
    // control that only revealed the field.
    expect(panel()).not.toBeNull()
    expect(setApproval).not.toHaveBeenCalled()
  })

  it('clears a reason left over from an abandoned decision', async () => {
    const { wrapper } = await mountActions()
    await openPanel(wrapper)
    await type('Typed, then thought better of it')

    await wrapper.find('button').trigger('click') // closes
    await flushPromises()
    expect(panel()).toBeNull()
    await openPanel(wrapper) // reopens

    // A note written against an earlier decision must not be submittable
    // against this one.
    expect(panel()!.value).toBe('')
  })

  it('sends the trimmed reason with the approval', async () => {
    const { wrapper, setApproval } = await mountActions()
    const submit = await openPanel(wrapper)
    await type('  Due diligence passed  ')

    await click(submit)

    expect(setApproval).toHaveBeenCalledWith('p1', true, 'Due diligence passed')
  })

  it('sends no reason at all when the field holds only whitespace', async () => {
    const { wrapper, setApproval } = await mountActions()
    const submit = await openPanel(wrapper)
    await type('   ')

    await click(submit)

    // The field is optional, and a blank string is not an answer — it would
    // land in the record as an empty stated reason.
    expect(setApproval).toHaveBeenCalledWith('p1', true, undefined)
  })

  it('asks to revoke when the partner is approved', async () => {
    const { wrapper, setApproval } = await mountActions(partner({ approvedForNewProjects: true }))
    const submit = await openPanel(wrapper)

    await click(submit)

    expect(setApproval).toHaveBeenCalledWith('p1', false, undefined)
  })

  it('closes the panel and names the partner once the write lands', async () => {
    const { wrapper } = await mountActions()
    const submit = await openPanel(wrapper)

    await click(submit)

    expect(panel()).toBeNull()
    expect(successToast).toHaveBeenCalledWith('Partner approved', 'Crescent Relief Foundation')
  })

  it('leaves the panel open and stays quiet when the write is rejected', async () => {
    const { wrapper, setApproval } = await mountActions()
    setApproval.mockResolvedValue({ isSuccess: false, error: 'Denied' })
    const submit = await openPanel(wrapper)

    await click(submit)

    // useApi already surfaced the server's reason. Closing the panel would
    // throw away a reason the user may want to edit and resend, and a success
    // toast would contradict the error one.
    expect(successToast).not.toHaveBeenCalled()
    expect(panel()).not.toBeNull()
  })

  it('sends one write however many times the submit is clicked', async () => {
    const { wrapper, setApproval } = await mountActions()
    let release: (v: unknown) => void = () => {}
    setApproval.mockReturnValue(new Promise((resolve) => { release = resolve }) as never)
    const submit = await openPanel(wrapper)

    submit.click()
    submit.click()
    submit.click()
    await flushPromises()

    expect(setApproval).toHaveBeenCalledTimes(1)
    release({ isSuccess: true, data: partner() })
  })

  describe('approving a Draft partner activates it', () => {
    // Approving says the partner is ready for work, and a Draft cannot take
    // any. Activation is no longer a step of its own — it rides on approval.
    const draft = () => partner({ status: { id: 'Draft', name: 'Draft', code: null } })

    it('sets the status to Active right after the approval lands', async () => {
      const { wrapper, setApproval, changeStatus } = await mountActions(draft())

      await click(await openPanel(wrapper))

      expect(setApproval).toHaveBeenCalledWith('p1', true, undefined)
      expect(changeStatus).toHaveBeenCalledWith('p1', 'Active')
      expect(setApproval.mock.invocationCallOrder[0]!).toBeLessThan(changeStatus.mock.invocationCallOrder[0]!)
      expect(successToast).toHaveBeenCalledWith('Partner approved and activated', 'Crescent Relief Foundation')
    })

    it('does not activate when the approval is rejected', async () => {
      const { wrapper, setApproval, changeStatus } = await mountActions(draft())
      setApproval.mockResolvedValue({ isSuccess: false, error: 'Denied' })

      await click(await openPanel(wrapper))

      expect(changeStatus).not.toHaveBeenCalled()
    })

    it('leaves the status alone on revoke', async () => {
      const { wrapper, changeStatus } = await mountActions(partner({
        status: { id: 'Draft', name: 'Draft', code: null },
        approvedForNewProjects: true,
      }))

      await click(await openPanel(wrapper))

      expect(changeStatus).not.toHaveBeenCalled()
    })

    it.each(['Active', 'Suspended', 'Archived'])('leaves a %s partner\'s status alone', async (id) => {
      // Only Draft moves. A suspended or archived partner is restored through
      // Change Status, where it reads as the decision it is.
      const { wrapper, changeStatus } = await mountActions(partner({ status: { id, name: id, code: null } }))

      await click(await openPanel(wrapper))

      expect(changeStatus).not.toHaveBeenCalled()
      expect(successToast).toHaveBeenCalledWith('Partner approved', 'Crescent Relief Foundation')
    })
  })
})
