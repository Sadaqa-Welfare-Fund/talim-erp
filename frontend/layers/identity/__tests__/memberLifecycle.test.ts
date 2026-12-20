import { describe, expect, it } from 'vitest'
import {
  lifecycleErrorToast,
  lifecycleState,
  SELF_LIFECYCLE_REASON,
} from '~~/layers/identity/utils/memberLifecycle'

describe('lifecycleState', () => {
  it('hides every action without authz.manage', () => {
    expect(lifecycleState({ canManage: false, isSelf: false, isActive: true }))
      .toEqual({ visible: [], disabledReason: null })
  })

  it('offers deactivate and delete for an active member', () => {
    expect(lifecycleState({ canManage: true, isSelf: false, isActive: true }))
      .toEqual({ visible: ['deactivate', 'delete'], disabledReason: null })
  })

  it('offers reactivate and delete for an inactive member', () => {
    expect(lifecycleState({ canManage: true, isSelf: false, isActive: false }))
      .toEqual({ visible: ['reactivate', 'delete'], disabledReason: null })
  })

  // Shown, not hidden: an admin on their own page learns why nothing is offered.
  it('shows the same actions on yourself, disabled with the reason', () => {
    expect(lifecycleState({ canManage: true, isSelf: true, isActive: true }))
      .toEqual({ visible: ['deactivate', 'delete'], disabledReason: SELF_LIFECYCLE_REASON })
  })
})

describe('lifecycleErrorToast', () => {
  it("repeats the server's detail", () => {
    const err = { data: { detail: 'This is the last active member who can manage access.' } }
    expect(lifecycleErrorToast('delete', 'Ana Lima', err)).toEqual({
      summary: "Couldn't delete Ana Lima",
      detail: 'This is the last active member who can manage access.',
    })
  })

  it.each([
    ['no data', {}],
    ['no detail', { data: {} }],
    ['empty detail', { data: { detail: '' } }],
    ['non-string detail', { data: { detail: 42 } }],
    ['null error', null],
    ['network error', new TypeError('Failed to fetch')],
  ])('falls back when there is %s', (_case, err) => {
    expect(lifecycleErrorToast('deactivate', 'Ana Lima', err)).toEqual({
      summary: "Couldn't deactivate Ana Lima",
      detail: 'The action did not complete.',
    })
  })
})
