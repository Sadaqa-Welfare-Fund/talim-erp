/**
 * The project form's write model: the shape the controls bind to, and the
 * mapping from that shape to the create/update payloads.
 *
 * Extracted from `ProjectForm.vue` so the part that decides WHAT GETS SENT is
 * testable without mounting the component — the split `campaign-form.ts` uses.
 * Validation stays in the component.
 */
import type { CreateProjectPayload, ProjectDetail, UpdateProjectPayload } from '~~/layers/projects/types/project'

export interface ProjectFormState {
  title: string
  description: string
  projectType: string | null
  priority: string | null
  year: number | null
  partnerId: string | undefined
  campaignId: string | undefined
  country: string | null
  cityId: string | null
  managerUserId: string | undefined
  startDate: Date | null
  endDate: Date | null
  isOngoing: boolean
  currency: string | null
  exchangeRateToBase: number | null
  targetQty: number | null
  beneficiaryCount: number | null
  tags: string[] // tagIds
}

/**
 * Form values seeded from a loaded project (edit), or blank (create).
 * Read gives an embedded `manager`; the write payloads take the flat id.
 */
export function projectFormStateFrom(p?: ProjectDetail): ProjectFormState {
  return {
    title: p?.title ?? '',
    description: p?.description ?? '',
    projectType: p?.projectType?.id ?? null,
    priority: p?.priority?.id ?? null,
    year: p?.year ?? null,
    partnerId: p?.partner?.id,
    campaignId: p?.campaign?.id,
    country: p?.country?.id ?? null,
    cityId: p?.city?.id ?? null,
    managerUserId: p?.manager?.id ?? undefined,
    startDate: p?.startDate ? new Date(p.startDate) : null,
    endDate: p?.endDate ? new Date(p.endDate) : null,
    isOngoing: p?.isOngoing ?? false,
    currency: p?.currency?.id ?? null,
    exchangeRateToBase: p?.exchangeRateToBase ?? 1,
    targetQty: p?.targetQty ?? null,
    beneficiaryCount: p?.beneficiaryCount ?? null,
    tags: p?.tags.map((t) => t.id) ?? [],
  }
}

/** The create body — the full flat shape. Callers validate first. */
export function buildCreateProjectPayload(form: ProjectFormState): CreateProjectPayload {
  return {
    title: form.title.trim(),
    year: form.year!,
    projectTypeId: form.projectType!,
    campaignId: form.campaignId ?? null,
    partnerId: form.partnerId!,
    countryId: form.country!,
    startDate: form.startDate!.toISOString(),
    endDate: form.isOngoing ? null : form.endDate!.toISOString(),
    priority: form.priority!,
    isOngoing: form.isOngoing,
    currencyId: form.currency!,
    exchangeRateToBase: form.exchangeRateToBase!,
    cityId: form.cityId,
    description: form.description.trim(),
    managerUserId: form.managerUserId!,
    targetQty: form.targetQty!,
    beneficiaryCount: form.beneficiaryCount!,
    tagIds: [...form.tags],
  }
}

/**
 * The editable slice only. Immutable fields (year/type/campaign/country/currency/
 * rate) are not sent. Every editable field goes every time — the PUT is a full
 * replace, so an omitted one is cleared.
 */
export function buildUpdateProjectPayload(form: ProjectFormState): UpdateProjectPayload {
  return {
    title: form.title.trim(),
    partnerId: form.partnerId!,
    startDate: form.startDate!.toISOString(),
    endDate: form.isOngoing ? null : form.endDate!.toISOString(),
    isOngoing: form.isOngoing,
    priority: form.priority!,
    cityId: form.cityId,
    description: form.description.trim(),
    managerUserId: form.managerUserId!,
    targetQty: form.targetQty!,
    beneficiaryCount: form.beneficiaryCount!,
    // Always sent, even empty: the edit is a full replace, and an omitted tagIds clears every tag.
    tagIds: [...form.tags],
  }
}
