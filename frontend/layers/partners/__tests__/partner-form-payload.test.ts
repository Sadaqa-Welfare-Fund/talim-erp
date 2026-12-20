import { describe, expect, it } from 'vitest'
import type { CreatePartnerBankAccount, PartnerDetail } from '~~/layers/partners/types/partner'
import {
  type FormState,
  GROUP_FIELDS,
  buildCompliancePayload,
  buildProfilePayload,
  formStateFrom,
} from '~~/layers/partners/constants/partner-form'

const COUNTRY = '714c4732-da7e-47d3-9014-727c7769733b'
const AREA = 'd35ecda4-8e8f-4085-89be-47dfd0688c9f'
const TAG = '5b1f0c2e-7a51-4d0e-9a3c-2f6c1b8d4e71'

function partner(overrides: Partial<PartnerDetail> = {}): PartnerDetail {
  return {
    id: 'p1',
    name: 'Crescent Relief Foundation',
    website: 'https://crescent.org',
    email: 'contact@crescent.org',
    phone: '+254700000000',
    address: {
      line1: '12 Moi Ave',
      line2: null,
      city: 'Nairobi',
      state: null,
      postalCode: null,
      country: { id: COUNTRY, name: 'Kenya' },
    },
    partnerType: { id: 'pt1', name: 'NGO' },
    status: { id: 'Active', name: 'Active' },
    riskLevel: { id: 'Low', name: 'Low' },
    dueDiligenceStatus: { id: 'NotStarted', name: 'Not Started' },
    mouSigned: false,
    approvedForNewProjects: false,
    recommendationSummary: null,
    countries: [{ id: COUNTRY, name: 'Kenya' }],
    languages: [{ id: 'l1', name: 'English' }],
    servedProgramAreas: [{ id: AREA, name: 'Education' }],
    programAreaJudgements: [{ id: AREA, name: 'Education', role: 'RecommendedFor' }],
    redFlags: [],
    tags: [{ id: TAG, name: 'Flood response' }],
    bankAccounts: [account('SAVED-ACCOUNT')],
    primaryContact: null,
    createdOnUtc: '2026-07-01T00:00:00Z',
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    dueDiligenceChangedOnUtc: null,
    dueDiligenceChangedBy: null,
    approvedOnUtc: null,
    approvedBy: null,
    approvalReason: null,
    mouSignedOnUtc: null,
    mouSignedBy: null,
    ...overrides,
  } as PartnerDetail
}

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
    isOfficial: true,
  }
}

describe('the group partition', () => {
  it('assigns every form field to exactly one group', () => {
    // The compile-time assertion in the module catches an UNASSIGNED field.
    // This catches the other half: a field listed under two groups, which would
    // make one edit mark two groups dirty.
    const assigned = [...GROUP_FIELDS.basic, ...GROUP_FIELDS.compliance, ...GROUP_FIELDS.banking]
    expect(new Set(assigned).size).toBe(assigned.length)

    const fields = Object.keys(formStateFrom(partner())) as (keyof FormState)[]
    expect([...assigned].sort()).toEqual([...fields].sort())
  })
})

describe('tags ownership', () => {
  it('belongs to the basic group, whose save is the profile write', () => {
    // Placed under compliance, a tag edit would light the wrong Save button and
    // ride on an endpoint that ignores it.
    expect(GROUP_FIELDS.basic).toContain('tags')
  })
})

describe('buildProfilePayload', () => {
  it('carries no compliance field and no status', () => {
    // Reusing the create payload here would send `status: 'Draft'` at a live
    // partner and push compliance fields at an endpoint that does not own them.
    const body = buildProfilePayload(formStateFrom(partner()), [])
    for (const forbidden of [
      'status',
      'riskLevel',
      'dueDiligenceStatus',
      'recommendationSummary',
      'redFlagIds',
      'programAreaJudgements',
    ]) {
      expect(body).not.toHaveProperty(forbidden)
    }
  })

  it('always transmits the collections the endpoint replaces', () => {
    // Full replace: an omitted list is emptied, not left alone. Silent data loss
    // is the failure mode, so the payload must never skip these.
    const body = buildProfilePayload(formStateFrom(partner()), [account('A')])
    expect(body.countryIds).toEqual([COUNTRY])
    expect(body.servedProgramAreaIds).toEqual([AREA])
    expect(body.bankAccounts).toHaveLength(1)
  })

  it('carries the tags the form holds, read back from the partner', () => {
    // Tags are a profile field: the profile write replaces them, so an edit that
    // omitted them would clear every tag the partner carries.
    const body = buildProfilePayload(formStateFrom(partner()), [])
    expect(body.tagIds).toEqual([TAG])
  })

  it('transmits an empty tagIds rather than omitting it', () => {
    const form = formStateFrom(partner({ tags: [] }))
    const body = buildProfilePayload(form, [])
    expect(body).toHaveProperty('tagIds', [])
  })

  it('does not alias the tags either', () => {
    const form = formStateFrom(partner())
    const body = buildProfilePayload(form, [])
    form.tags.push('another-tag')
    expect(body.tagIds).toEqual([TAG])
  })

  it('carries no languageIds — the endpoint stopped accepting them', () => {
    // A partner's languages are derived from its active contacts. An unknown
    // JSON property is IGNORED rather than rejected, so sending this would
    // answer 200 and drop the value — and the form reassigns from the response,
    // so the user would watch their edit revert in place.
    const body = buildProfilePayload(formStateFrom(partner()), []) as unknown as Record<string, unknown>
    expect(body).not.toHaveProperty('languageIds')
  })

  it('does not alias the form, so later edits cannot leak into a sent payload', () => {
    const form = formStateFrom(partner())
    const body = buildProfilePayload(form, [account('A')])
    form.countries.push('another-country')
    expect(body.countryIds).toEqual([COUNTRY])
  })
})

describe('buildCompliancePayload', () => {
  it('carries no profile field', () => {
    const body = buildCompliancePayload(formStateFrom(partner()))
    for (const forbidden of ['name', 'email', 'countryIds', 'servedProgramAreaIds', 'bankAccounts', 'tagIds']) {
      expect(body).not.toHaveProperty(forbidden)
    }
  })

  it('omits riskLevel — the server derives it from the assessment score', () => {
    const body = buildCompliancePayload(formStateFrom(partner()))

    expect(body).not.toHaveProperty('riskLevel')
  })

  it('collapses the three judgement pickers back into one list', () => {
    const form = formStateFrom(partner())
    form.recommendedFor = ['a']
    form.cautionFor = ['b']
    form.avoidFor = ['c']

    expect(buildCompliancePayload(form).programAreaJudgements).toEqual([
      { programAreaId: 'a', role: 'RecommendedFor' },
      { programAreaId: 'b', role: 'CautionFor' },
      { programAreaId: 'c', role: 'AvoidFor' },
    ])
  })
})

/**
 * The property the whole design rests on.
 *
 * Basic and Banking share one full-replace endpoint, so each save has to send
 * the other's fields too. Taking them from the LIVE form would make each button
 * persist edits nobody asked it to; taking them from the last saved state keeps
 * each button honest while still sending a complete object.
 */
describe('a group save sends only its own group’s edits', () => {
  const saved = partner()

  /** The user has edited both groups and saved neither. */
  function pending() {
    const live = formStateFrom(saved)
    live.name = 'EDITED NAME'
    return {
      live,
      pristine: formStateFrom(saved),
      liveAccounts: [account('EDITED-ACCOUNT')],
      pristineAccounts: saved.bankAccounts as CreatePartnerBankAccount[],
    }
  }

  it('saving Basic sends the edited name and the SAVED accounts', () => {
    const { live, pristineAccounts } = pending()
    const body = buildProfilePayload(live, pristineAccounts)

    expect(body.name).toBe('EDITED NAME')
    expect(body.bankAccounts[0]!.accountNo).toBe('SAVED-ACCOUNT')
  })

  it('saving Banking sends the edited account and the SAVED name', () => {
    const { pristine, liveAccounts } = pending()
    const body = buildProfilePayload(pristine, liveAccounts)

    expect(body.bankAccounts[0]!.accountNo).toBe('EDITED-ACCOUNT')
    expect(body.name).toBe('Crescent Relief Foundation')
  })

  it('converges on the same state whichever group is saved first', () => {
    // Basic first, then Banking against the server state it produced.
    const a = pending()
    const first = buildProfilePayload(a.live, a.pristineAccounts)
    const afterFirst = formStateFrom(partner({ name: first.name }))
    const basicThenBanking = buildProfilePayload(afterFirst, a.liveAccounts)

    // Banking first, then Basic against the server state it produced.
    const b = pending()
    const other = buildProfilePayload(b.pristine, b.liveAccounts)
    const bankingThenBasic = buildProfilePayload(b.live, other.bankAccounts)

    expect(basicThenBanking.name).toBe(bankingThenBasic.name)
    expect(basicThenBanking.bankAccounts).toEqual(bankingThenBasic.bankAccounts)
    expect(basicThenBanking.name).toBe('EDITED NAME')
    expect(basicThenBanking.bankAccounts[0]!.accountNo).toBe('EDITED-ACCOUNT')
  })
})
