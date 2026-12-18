/**
 * The campaign form's write model: the shape the controls bind to, and the
 * mapping from that shape to the create/update payloads.
 *
 * Extracted from `CampaignForm.vue` so the part that decides WHAT GETS SENT is
 * testable without mounting the component — the same split `contact-form.ts`
 * uses for `ContactForm.vue`. Validation stays in the component.
 */
import type { CampaignDetail, CreateCampaignPayload, UpdateCampaignPayload } from '~~/layers/campaigns/types/campaign'

export interface CampaignFormState {
  name: string
  campaignTypeId: string | null
  startDate: Date | null
  endDate: Date | null
  description: string
  managerUserId: string | undefined
  tags: string[] // tagIds
  status: string
}

/**
 * Form values seeded from a loaded campaign (edit), or blank (create).
 * Read gives an embedded `manager`; the write payloads take the flat id.
 */
export function campaignFormStateFrom(c?: CampaignDetail): CampaignFormState {
  return {
    name: c?.name ?? '',
    campaignTypeId: c?.campaignType?.id ?? null,
    startDate: c?.startDate ? new Date(c.startDate) : null,
    endDate: c?.endDate ? new Date(c.endDate) : null,
    description: c?.description ?? '',
    managerUserId: c?.manager?.id ?? undefined,
    tags: c?.tags.map((t) => t.id) ?? [],
    status: 'Draft',
  }
}

/**
 * The update body. Callers validate first: type, dates and manager are set by
 * the time this runs. `status` is never sent — it changes only through the
 * status endpoint.
 */
export function buildUpdateCampaignPayload(form: CampaignFormState): UpdateCampaignPayload {
  return {
    name: form.name.trim(),
    campaignTypeId: form.campaignTypeId!,
    startDate: form.startDate!.toISOString(),
    endDate: form.endDate!.toISOString(),
    description: form.description.trim() || null,
    managerUserId: form.managerUserId!,
    // Always sent, even empty: the edit is a full replace, and an omitted tagIds clears every tag.
    tagIds: [...form.tags],
  }
}

/** The create body: the update fields plus the birth-only status. */
export function buildCreateCampaignPayload(form: CampaignFormState): CreateCampaignPayload {
  return { ...buildUpdateCampaignPayload(form), status: form.status }
}
