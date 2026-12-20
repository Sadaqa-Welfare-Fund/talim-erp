import type { PartnerDetail } from '../../types/partner'

export const ref_ = (id: string, name: string) => ({ id, name, code: null })

/** A complete `PartnerDetail` — active, onboarded, rated — typed in full so a wire change breaks here. */
export function partnerDetail(overrides: Partial<PartnerDetail> = {}): PartnerDetail {
  return {
    id: 'p1',
    name: 'Crescent Relief Foundation',
    website: null,
    email: 'ops@crescent.org',
    phone: '+254 700 000 000',
    address: null,
    partnerType: ref_('t-ngo', 'NGO'),
    status: ref_('Active', 'Active'),
    riskLevel: ref_('Low', 'Low'),
    dueDiligenceStatus: ref_('Approved', 'Approved'),
    mouSigned: true,
    approvedForNewProjects: true,
    recommendationSummary: null,
    countries: [],
    languages: [],
    servedProgramAreas: [],
    programAreaJudgements: [],
    redFlags: [],
    tags: [],
    bankAccounts: [],
    primaryContact: null,
    assessmentScore: 3.83,
    createdOnUtc: '2026-01-01T00:00:00Z',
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
  }
}
