import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
const putMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, put: putMock }))

import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import type { CreatePartnerBankAccount, PartnerDetail } from '~~/layers/partners/types/partner'

// Adding a bank account rides on the profile's FULL-REPLACE write. Every other
// profile field has to travel with it unchanged — taken from a FRESH read, so a
// change someone else saved since this page loaded is sent back, not undone.

const COUNTRY = '714c4732-da7e-47d3-9014-727c7769733b'

function account(accountNo: string): CreatePartnerBankAccount {
  return {
    accountNo,
    accountName: 'Crescent Relief',
    bankName: 'KCB',
    branch: null,
    address: null,
    swiftCode: null,
    iban: null,
    currency: 'KES',
    isOfficial: false,
  }
}

function partner(overrides: Partial<PartnerDetail> = {}): PartnerDetail {
  return {
    id: 'p1',
    name: 'Crescent Relief Foundation',
    website: null,
    email: 'contact@crescent.org',
    phone: null,
    address: {
      line1: '12 Moi Ave',
      line2: null,
      city: { id: 'ci-1', name: 'Nairobi' },
      state: null,
      postalCode: null,
      country: { id: COUNTRY, name: 'Kenya' },
    },
    partnerType: { id: 'pt1', name: 'NGO' },
    status: { id: 'Active', name: 'Active' },
    dueDiligenceStatus: { id: 'NotStarted', name: 'Not Started' },
    recommendationSummary: null,
    countries: [{ id: COUNTRY, name: 'Kenya' }],
    languages: [],
    servedProgramAreas: [{ id: 'pa1', name: 'Education' }],
    programAreaJudgements: [],
    redFlags: [],
    tags: [{ id: 't1', name: 'Flood response' }],
    bankAccounts: [account('SAVED')],
    ...overrides,
  } as PartnerDetail
}

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  putMock.mockReset()
})

describe('usePartnerStore.addBankAccount', () => {
  it('re-reads the partner, then sends its profile back with the new account appended', async () => {
    getMock.mockResolvedValue(partner())
    putMock.mockResolvedValue(partner({ bankAccounts: [account('SAVED'), account('NEW')] }))
    const store = usePartnerStore()

    const res = await store.addBankAccount('p1', account('NEW'))

    expect(getMock).toHaveBeenCalledWith('/api/partners/p1')
    expect(putMock).toHaveBeenCalledWith('/api/partners/p1', {
      name: 'Crescent Relief Foundation',
      partnerTypeId: 'pt1',
      email: 'contact@crescent.org',
      phone: null,
      website: null,
      addressLine1: '12 Moi Ave',
      addressLine2: null,
      addressCityId: 'ci-1',
      addressState: null,
      addressPostalCode: null,
      addressCountryId: COUNTRY,
      countryIds: [COUNTRY],
      servedProgramAreaIds: ['pa1'],
      tagIds: ['t1'],
      bankAccounts: [account('SAVED'), account('NEW')],
    })
    expect(res.isSuccess).toBe(true)
    expect(store.current?.bankAccounts).toHaveLength(2)
  })

  it('builds from the fresh read, not the copy on screen', async () => {
    getMock.mockResolvedValueOnce(partner({ name: 'Old name' }))
    const store = usePartnerStore()
    await store.fetchOne('p1')

    getMock.mockResolvedValueOnce(partner({ name: 'Renamed elsewhere' }))
    putMock.mockResolvedValue(partner())
    await store.addBankAccount('p1', account('NEW'))

    expect(putMock.mock.calls[0]![1]).toMatchObject({ name: 'Renamed elsewhere' })
  })

  it('writes nothing when the re-read fails, and keeps the partner on screen', async () => {
    getMock.mockResolvedValueOnce(partner())
    const store = usePartnerStore()
    await store.fetchOne('p1')

    getMock.mockRejectedValueOnce(new Error('boom'))
    const res = await store.addBankAccount('p1', account('NEW'))

    expect(putMock).not.toHaveBeenCalled()
    expect(res.isSuccess).toBe(false)
    expect(store.current?.name).toBe('Crescent Relief Foundation')
  })
})
