<script setup lang="ts">
import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import {
  type FormGroup,
  type FormState,
  GROUP_FIELDS,
  addressErrors,
  buildCompliancePayload,
  buildProfilePayload,
  formStateFrom,
} from '~~/layers/partners/constants/partner-form'
import type {
  CreatePartnerBankAccount,
  CreatePartnerPayload,
  PartnerDetail,
} from '~~/layers/partners/types/partner'
import { isValidEmail, isValidPhone, isValidUrl } from '~~/layers/shared/utils/field-formats'

// `edit` prefills from `initial` and disables the (out-of-scope) save; `create`
// is the default. The field layout is shared — only seed, submit, and cancel branch.
const props = withDefaults(defineProps<{ mode?: 'create' | 'edit'; initial?: PartnerDetail }>(), {
  mode: 'create',
  initial: undefined,
})

/**
 * Options that keep whatever this partner already holds.
 *
 * The directory offers ACTIVE rows only, so a value retired since this partner
 * was written would be absent, the select would show its bare id in place of a
 * name, and the field would read as broken while the form state still held the
 * value. Saving untouched preserves it; picking another option replaces it —
 * and on a MULTI-select a dropped member is quieter still, because a set losing
 * one entry looks like a set.
 *
 * CURATED CATALOGUES ONLY. `dueDiligenceStatus` is enum-backed: no curation screen
 * manages it, so no row can be retired and there is nothing to reinstate. Wrapping
 * it would be dead code implying a hazard it cannot have.
 *
 * Create mode passes nothing and therefore gets the plain directory.
 */
const addressCountryOptions = computed(() => cat.optionsWith('country', props.initial?.address?.country))
const countryOptions = computed(() => cat.optionsWith('country', props.initial?.countries))
/**
 * What this partner already holds on the programme-area catalogue, across all four pickers: the partner's own claim
 * and the three judgement roles read the same catalogue, so a retired area must survive in whichever of them holds
 * it. Every picker gets the whole list as its `initial`.
 */
const heldProgramAreas = computed(() => [
  ...(props.initial?.servedProgramAreas ?? []),
  ...(props.initial?.programAreaJudgements ?? []),
])

const partner = usePartnerStore()
const cat = useCataloguesStore()
const toast = useAppToast()
const confirm = useAppConfirm()

// Load exactly the catalogues this form's pickers use — one `?types=` request,
// cached/deduped by the service.
onMounted(() =>
  cat.ensureLoaded([
    'partnerType',
    'country',
    // No `language`: a partner's languages are derived from its contacts and
    // this form has no control for them. Still loaded by the surfaces that DO
    // render it — the list's filter popover and the contact form.
    'programArea',
    'redFlag',
    'dueDiligenceStatus',
    'tag',
  ]),
)

const isEdit = computed(() => props.mode === 'edit')
// Edit cancels back to the partner's detail; create back to the list.
const cancelTo = computed(() =>
  isEdit.value && props.initial ? `/partners/${props.initial.id}` : '/partners',
)

// Form fields hold catalogue *ids* (entity) or *codes* (enum), matching the
// write payload. Multiselect fields hold arrays of ids.

const form = reactive<FormState>({
  name: '',
  partnerType: null,
  dueDiligenceStatus: null,
  email: '',
  phone: '',
  website: '',
  addressLine1: '',
  addressLine2: '',
  addressCityId: null,
  addressState: '',
  addressPostalCode: '',
  addressCountry: null,
  countries: [],
  programAreas: [],
  tags: [],
  recommendedFor: [],
  cautionFor: [],
  avoidFor: [],
  redFlags: [],
  recommendationSummary: '',
})

const bankAccounts = ref<CreatePartnerBankAccount[]>([])

/**
 * The last state the server confirmed — the baseline for two separate jobs.
 *
 * 1. Detecting which groups hold unsaved changes.
 * 2. Supplying the fields a save must transmit but does not own, so that a
 *    FULL REPLACE stays complete without persisting edits from another group.
 *
 * Cloned rather than referenced: sharing structure with `form` would make the
 * baseline track the edits it is supposed to be compared against.
 */
const pristineForm = ref<FormState>(clone(form))
const pristineBankAccounts = ref<CreatePartnerBankAccount[]>([])

/** Values here are strings, arrays of strings, and flat objects — JSON-safe. */
function clone<T>(value: T): T {
  return JSON.parse(JSON.stringify(value)) as T
}

/** Re-baselines from whatever the form currently holds. */
function capturePristine() {
  pristineForm.value = clone(form)
  pristineBankAccounts.value = bankAccounts.value.map((a) => ({ ...a }))
}

/**
 * Which groups differ from the last saved state.
 *
 * Bank accounts are compared separately because they live outside `FormState`,
 * which is also why `GROUP_FIELDS.banking` is empty.
 */
const dirty = computed<Record<FormGroup, boolean>>(() => ({
  basic: GROUP_FIELDS.basic.some(
    (f) => JSON.stringify(form[f]) !== JSON.stringify(pristineForm.value[f]),
  ),
  compliance: GROUP_FIELDS.compliance.some(
    (f) => JSON.stringify(form[f]) !== JSON.stringify(pristineForm.value[f]),
  ),
  banking:
    JSON.stringify(bankAccounts.value) !== JSON.stringify(pristineBankAccounts.value),
}))

const anyDirty = computed(() => Object.values(dirty.value).some(Boolean))


// Prefill in edit mode. Runs synchronously at setup — the page passes `initial`
// only once the partner is loaded.
if (props.mode === 'edit' && props.initial) {
  Object.assign(form, formStateFrom(props.initial))
  bankAccounts.value = props.initial.bankAccounts.map((b) => ({ ...b }))
  // The seeded values ARE the last saved state.
  capturePristine()
}

const dialogVisible = ref(false)
const editingIndex = ref<number | null>(null)
const editingAccount = computed(() =>
  editingIndex.value === null ? null : (bankAccounts.value[editingIndex.value] ?? null),
)

const errors = ref<Record<string, string>>({})

/**
 * Which groups the user has actually tried to save. Per group, not global:
 * attempting Compliance must not light up error counts on Basic, which the user
 * has not asked to save and may still be filling in.
 *
 * Create attempts all three at once.
 */
const submitted = reactive<Record<FormGroup, boolean>>({
  basic: false,
  compliance: false,
  banking: false,
})

const attemptedGroups = computed(() =>
  (Object.keys(submitted) as FormGroup[]).filter((g) => submitted[g]),
)

function openAdd() {
  editingIndex.value = null
  dialogVisible.value = true
}
function openEdit(i: number) {
  editingIndex.value = i
  dialogVisible.value = true
}
function removeAccount(i: number) {
  bankAccounts.value.splice(i, 1)
}
function onSaveAccount(account: CreatePartnerBankAccount) {
  if (editingIndex.value === null) bankAccounts.value.push(account)
  else bankAccounts.value[editingIndex.value] = account
}

// ONE TIER NOW. The server requires name (<= 300), partnerTypeId and email on
// the profile write, plus dueDiligenceStatus on the compliance write — which the
// create path no longer touches at all.
//
// COUNTRIES AND PROGRAMAREAS USED TO BE A SECOND TIER, a product rule laid on
// top of the server's. They are optional now: a partner recorded before anyone
// knows which countries it operates in is still a partner, and blocking the
// record until somebody guesses is how the guess gets recorded instead.
//
// PHONE AND THE ADDRESS USED TO BE ON THE ENFORCED LIST and are optional now.
// The address is optional AND partial: line 1 and the country are its anchor,
// the city is not. That rule lives in the write model beside the payload
// builders, where it is testable on its own — see `addressErrors`.
//
// RISK LEVEL USED TO BE ON THAT LIST and is not a field here any more: it is
// derived from the partner's assessment score. There is nothing to ask for —
// recording a rating is what moves it.
//
// LANGUAGES USED TO BE ON THAT LIST and are not a field here any more: they are
// derived from the partner's active contacts. That derivation can legitimately
// be empty now — a contact's language is optional, so a partner's contacts may
// speak nothing recorded at all — and this form still has no control for it
// regardless. It could not have lived here anyway: a partner is created before
// it has a single contact.
//
// website, addressLine2, addressState, addressPostalCode, redFlags, the three
// judgement lists, recommendationSummary and bankAccounts are optional in both
// tiers. website is still format-checked once it holds anything.
//
// Optional never means "leave it alone": the profile write is a FULL REPLACE, so
// an omitted field is CLEARED. The form always submits every field it owns, and
// blank is submitted as blank on purpose.
type Errors = Record<string, string>

function validateBasic(e: Errors) {
  const req = (v: string) => !!v.trim()

  if (!req(form.name)) e.name = 'Partner name is required'
  else if (form.name.trim().length > 300) e.name = 'Partner name must be 300 characters or fewer'
  if (!form.partnerType) e.partnerType = 'Partner type is required'

  if (!req(form.email)) e.email = 'Email is required'
  else if (!isValidEmail(form.email)) e.email = 'Enter a valid email address'

  // Optional now, and still checked once it holds anything. The example is doing work: parentheses are only
  // valid around the leading group, so a user typing `+1 (555) …` needs to be shown the form that passes.
  if (req(form.phone) && !isValidPhone(form.phone))
    e.phone = 'Enter a valid phone number, e.g. +1 555 010 9999'

  if (req(form.website) && !isValidUrl(form.website))
    e.website = 'Enter a valid URL (https://…)'

  // The address is optional and partial, and the rule that decides both lives in the write model. Merged
  // rather than returned, so it reports through the same per-group error counting as everything else.
  Object.assign(e, addressErrors(form))
}

function validateCompliance(e: Errors) {
  if (!form.dueDiligenceStatus) e.dueDiligenceStatus = 'Due diligence status is required'
}

/** Bank accounts are validated inside the dialog that edits them. */
function validateBanking(_e: Errors) {}

const GROUP_VALIDATORS: Record<FormGroup, (e: Errors) => void> = {
  basic: validateBasic,
  compliance: validateCompliance,
  banking: validateBanking,
}

/**
 * Validates exactly the groups named, and reports errors for those groups only.
 *
 * Scoped rather than global so an unfinished field in one group cannot block
 * saving another that has its own endpoint. `errors` is replaced wholesale, so
 * groups outside `groups` stop reporting — which is the point: the user is not
 * being told about work they have not tried to submit.
 */
function validateGroups(groups: readonly FormGroup[]): boolean {
  const e: Errors = {}
  for (const g of groups) GROUP_VALIDATORS[g](e)
  errors.value = e
  return Object.keys(e).length === 0
}

/**
 * What a create validates. Compliance is excluded because its one required field is no longer on the create
 * surface at all; banking has no rules of its own, since the dialog validates the accounts.
 *
 * There is deliberately no `ALL_GROUPS` beside it: nothing validates all three, and a constant kept for the
 * shape of a list nobody reads is the kind of thing the next editor deletes anyway.
 */
const CREATE_GROUPS = ['basic', 'banking'] as const

// After the first submit attempt, keep validation in sync as the user edits —
// and with it the per-group counts, so a group's tally falls as its fields are
// fixed instead of going stale until the next submit.
watch(
  form,
  () => {
    if (!attemptedGroups.value.length) return
    validateGroups(attemptedGroups.value)
    void nextTick(syncSectionErrors)
  },
  { deep: true },
)




/**
 * Create takes everything in one request: the two slices minus the one field the endpoint does not accept, plus
 * a starting status. Composing it from the same builders is what keeps create and edit from drifting apart
 * field by field — but it is spelled out rather than spread wholesale, because a blind spread is how the
 * discarded due-diligence status got onto the wire in the first place.
 */
function buildPayload(): CreatePartnerPayload {
  const compliance = buildCompliancePayload(form)
  return {
    ...buildProfilePayload(form, bankAccounts.value),
    recommendationSummary: compliance.recommendationSummary,
    redFlagIds: compliance.redFlagIds,
    programAreaJudgements: compliance.programAreaJudgements,
    // Create is limited to Draft; changing it later is an act with its own endpoint.
    status: 'Draft',
  }
}

/**
 * The unit the PANELS collapse and report by. Not the unit of saving.
 *
 * Validation, dirtiness and the payload are keyed by `FormGroup`, because that is the API's own partition:
 * `basic` and `banking` are the two halves of one `PUT /api/partners/{id}` and `compliance` is its own
 * endpoint. The panels are keyed by section instead, and the two coincide everywhere except the basic group,
 * which is two panels — the identity fields and the location fields, which a reader treats as two things and
 * wants to close independently.
 */
type FormSection = 'identity' | 'location' | 'compliance' | 'banking'

/**
 * Open state per section. Every panel starts OPEN: the form is short enough that hiding part of it by
 * default would only cost the user a click, and collapsing is a tool they reach for once a panel is done
 * rather than a state the form imposes.
 */
const openState = reactive<Record<FormSection, boolean>>({
  identity: true,
  location: true,
  compliance: true,
  banking: true,
})



/**
 * How many invalid fields each SECTION holds, so a COLLAPSED panel can say so on
 * its header. Without it, a submit blocked by a field the user cannot see does
 * nothing they can perceive, and the button reads as broken.
 *
 * A count rather than a plain red mark: it answers the next question, which is
 * how much work is hiding in there.
 *
 * Counted per section rather than per group. With the basic group split across two panels, a group-wide count
 * would let a panel announce issues that all live in its sibling — the panel below would say "2 issues" and
 * the two would be in neither of the fields its own header covers.
 *
 * Counting rather than force-opening the panels is deliberate too. An empty form has errors in every one of
 * them, so expanding them all would blow the whole form open — spending the organisation the user built
 * exactly when the form is at its longest. They keep the choice of what to open.
 */
const sectionErrors = reactive<Record<FormSection, number>>({
  identity: 0,
  location: 0,
  compliance: 0,
  banking: 0,
})

/**
 * Recounts from the DOM rather than from a field → group map. A map has to be
 * kept in step with `validate()`, and a required field added without a matching
 * entry would leave its group reading "no problems" while blocking submit —
 * quietly restoring the very bug this exists to fix.
 *
 * Safe to count `.app-invalid` directly: the invalid field theme in app.config.ts
 * puts it on one element per field (the input, or the select's trigger), never
 * nested.
 *
 * MUST run after Vue has re-rendered. `validate()` only writes `errors`; the
 * classes those bindings drive do not exist until the next tick.
 */
function syncSectionErrors() {
  for (const section of Object.keys(sectionErrors) as FormSection[]) {
    sectionErrors[section] = document.querySelectorAll(`[data-form-section="${section}"] .app-invalid`).length
  }
}

const issueLabel = (n: number) => `${n} ${n === 1 ? 'issue' : 'issues'}`

/**
 * Scrolls to the first thing needing attention, in document order: the invalid
 * field itself when its group is open, or that group's header when it is not.
 *
 * The fallback is the whole point. Collapsed section content stays mounted
 * (`:unmount-on-hide="false"`), so the field is findable but hidden — and `scrollIntoView`
 * does nothing to an element with no layout box.
 */
function scrollToFirstProblem() {
  const field = document.querySelector('.app-invalid')
  if (!field) return
  const sectionEl = field.closest('[data-form-section]')
  const section = sectionEl?.getAttribute('data-form-section') as FormSection | undefined
  const target = section && !openState[section] ? sectionEl!.querySelector('[data-panel-header]') : field
  target?.scrollIntoView({ behavior: 'smooth', block: 'center' })
}

/**
 * Per-group saving makes "saved one group, left another pending" reachable for
 * the first time, and nothing about the page would otherwise say so on the way
 * out.
 */
onBeforeRouteLeave(() => {
  if (!isEdit.value || !anyDirty.value) return true

  // A navigation guard may return a Promise, so this is the themed dialog every
  // other confirmation in the app uses rather than `window.confirm`.
  //
  // Settling is the delicate part. `useAppConfirm` fires `onHide` on
  // EVERY close — including after `accept` and after `reject` — and fires ONLY
  // `onHide` when the user dismisses with Escape, the mask, or the close icon.
  // So `onHide` is required (without it a dismissal leaves the promise pending
  // and the navigation hangs with no way back), and the latch is required
  // (without it the late `onHide` would try to resolve a second time).
  return new Promise<boolean>((resolve) => {
    let settled = false
    const settle = (leave: boolean) => {
      if (settled) return
      settled = true
      resolve(leave)
    }

    confirm.require({
      header: 'Leave without saving?',
      message: 'This partner has unsaved changes. Leaving now discards them.',
      acceptLabel: 'Discard changes',
      rejectLabel: 'Keep editing',
      acceptProps: { severity: 'danger' },
      rejectProps: { severity: 'secondary', text: true },
      accept: () => settle(true),
      reject: () => settle(false),
      onHide: () => settle(false),
    })
  })
})

/** Which group's save is in flight, so only that button shows a spinner. */
const saving = ref<FormGroup | null>(null)

const GROUP_LABELS: Record<FormGroup, string> = {
  basic: 'Basic information',
  compliance: 'Compliance',
  banking: 'Bank details',
}

/**
 * Saves one group in edit mode.
 *
 * The `groups` argument is what the user is TOLD they are saving; the payload
 * may legitimately be wider, because Basic and Banking share one full-replace
 * endpoint. Everything outside the saved group comes from `pristineForm` /
 * `pristineBankAccounts`, so the extra breadth carries last-saved values only.
 */
async function saveGroup(group: FormGroup) {
  if (saving.value || !props.initial) return

  // Basic and Banking are one request at the wire. Saving Banking therefore
  // pushes Basic's stored values through the profile validator, and a partner
  // whose stored data fails today's rules would answer a bank-account save with,
  // say, an email error — unexplainable from where the user is standing. Say it
  // plainly instead. REMOVE THIS once bank accounts get their own endpoint.
  const gate: readonly FormGroup[] = group === 'banking' ? ['banking', 'basic'] : [group]

  for (const g of gate) submitted[g] = true
  if (!validateGroups(gate)) {
    await nextTick()
    syncSectionErrors()
    // No forced expanding: a collapsed group with problems now carries a count
    // on its header, and taking the user's layout apart for them is the thing
    // that count exists to avoid.
    scrollToFirstProblem()
    // Bank accounts carry no rules of their own (the dialog validates them), so
    // a blocked Banking save can only have come from Basic. Naming it is the
    // whole point — the alternative is the server answering a bank-account save
    // with an email error.
    if (group === 'banking') {
      toast.error(
        'Fix Basic information first',
        'Bank details are saved in the same request as the profile, so both have to be valid.',
      )
    }
    return
  }

  saving.value = group
  try {
    const id = props.initial.id
    const res
      = group === 'compliance'
        ? await partner.updateCompliance(id, buildCompliancePayload(form))
        : await partner.updateProfile(
            id,
            group === 'basic'
              ? buildProfilePayload(form, pristineBankAccounts.value)
              : buildProfilePayload(pristineForm.value, bankAccounts.value),
          )

    if (!res.isSuccess) return // useApi already toasted the server's reason

    reseedFrom(res.data, group)
    toast.success(`${GROUP_LABELS[group]} saved`, res.data.name)
  }
  finally {
    saving.value = null
  }
}

/**
 * Adopts a saved response WITHOUT discarding work in progress.
 *
 * The whole baseline is refreshed, because the response is the server's truth
 * for every field. But form values are re-seeded for the SAVED group only — a
 * blanket re-seed would wipe unsaved edits sitting in the other groups, which is
 * the most destructive bug available in this flow.
 */
function reseedFrom(d: PartnerDetail, saved: FormGroup) {
  const fresh = formStateFrom(d)

  if (saved === 'basic') for (const f of GROUP_FIELDS.basic) assignField(f, fresh)
  if (saved === 'compliance') for (const f of GROUP_FIELDS.compliance) assignField(f, fresh)
  if (saved === 'banking') bankAccounts.value = d.bankAccounts.map((b) => ({ ...b }))

  pristineForm.value = fresh
  pristineBankAccounts.value = d.bankAccounts.map((b) => ({ ...b }))

  submitted[saved] = false
  validateGroups(attemptedGroups.value)
  void nextTick(syncSectionErrors)
}

function assignField<K extends keyof FormState>(key: K, from: FormState) {
  form[key] = from[key]
}

async function onSubmit() {
  for (const g of CREATE_GROUPS) submitted[g] = true
  if (!validateGroups(CREATE_GROUPS)) {
    // Both of the following read the DOM, so they have to wait for the render
    // that turns `errors` into `app-invalid`. Reading it in the same tick as
    // `validate()` is why a blocked submit used to do nothing at all.
    await nextTick()
    syncSectionErrors()
    scrollToFirstProblem()
    return
  }
  const res = await partner.create(buildPayload())
  if (!res.isSuccess) {
    applyServerErrors(res.errors)
    return // useApi already toasted the server's reason
  }
  toast.success('Partner created', res.data.name)
  navigateTo(`/partners/${res.data.id}`)
}

/**
 * Puts the server's field messages on the fields they name.
 *
 * The dictionary is keyed by the C# property name, so the first segment is lower-cased to match `FormState`. A
 * message for a field this form does not own is dropped rather than shown under a made-up key — the toast has
 * already carried the general reason.
 *
 * This is what makes "A partner named 'X' already exists." land under the name input instead of only in a
 * toast: the rule is enforced by a unique index on the server, and the response names the field the user has to
 * change.
 */
function applyServerErrors(server?: Record<string, string[]>) {
  if (!server) return

  const mapped: Errors = {}
  for (const [key, messages] of Object.entries(server)) {
    const field = key.charAt(0).toLowerCase() + key.slice(1)
    if (field in form) mapped[field] = messages.join(' ')
  }
  if (!Object.keys(mapped).length) return

  errors.value = { ...errors.value, ...mapped }
  // The two DOM reads below have to wait for the render that turns these into app-invalid classes, the same way
  // a blocked submit does.
  void nextTick(syncSectionErrors)
  scrollToFirstProblem()
}

/**
 * Section chrome matched to `AppCard`, so a collapsible group reads as the same
 * box as every other card in the app — only with a toggle.
 *
 * The header's vertical padding (in the template) is SYMMETRIC on purpose. A
 * collapsed section is only its header, so an uneven top/bottom leaves the
 * title visibly off-centre in the box. The header's bottom padding doubles as
 * the gap to the first field when expanded.
 */
function panelClass(section: FormSection) {
  // The border only REINFORCES a flagged panel; the header's count chip is what
  // carries the meaning. Colour alone fails anyone who cannot perceive it —
  // the same discipline the contacts roster applies to inactive rows.
  const border = sectionErrors[section]
    ? 'border-rose-300 dark:border-rose-800'
    : 'border-surface-200 dark:border-surface-700'
  return ` border ${border} bg-surface-0 dark:bg-surface-800`
}
</script>

<template>
  <form class="space-y-5" @submit.prevent="onSubmit">
    <!-- FOUR PANELS, THREE WRITES. Identity and Location are one group — a single
         `PUT /api/partners/{id}` — but two panels, because a reader treats "who is
         this partner" and "where is it" as two things and wants to close one
         without closing the other. Compliance and Banking are each their own
         endpoint and therefore their own panel.
         So the PANEL is keyed by section and the WRITE by group, and the two
         coincide everywhere except here. -->
    <!-- `data-form-section` is what the error counting walks up to. It lives on
         a wrapper rather than on the section box so it cannot depend on how a
         component forwards attributes to its root — a silent failure here would take the
         reveal down with it. Section rather than group: a group-wide count would
         let this panel announce issues that all live in the one below it. -->
    <div data-form-section="identity">
      <div :class="panelClass('identity')">
        <div data-panel-header class="flex items-center justify-between gap-2 px-5 py-5">
          <div class="flex flex-1 items-center justify-between gap-3">
            <h2
              class="flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400"
            >
              <UIcon name="i-lucide-building-2" class="text-sm text-primary-500 dark:text-primary-400" />
              Basic information
            </h2>
            <!-- Only while collapsed: expanded, the invalid fields are visible
                 where they live and a header tally would just repeat them. -->
            <div class="flex items-center gap-2">
              <AppStatusChip
                v-if="!openState.identity && sectionErrors.identity"
                tone="danger"
                :label="issueLabel(sectionErrors.identity)"
              />
              <!-- Unsaved work has to be visible without opening the panel. The chip is the GROUP's, so it
                   shows on both of the basic panels — they are one write. -->
              <AppStatusChip v-if="isEdit && dirty.basic" tone="warn" label="Unsaved" />
            </div>
          </div>
          <!-- A chevron rather than plus/minus: plus/minus is the tree-node
               idiom and reads as add/remove, while a chevron shows a region
               opening and closing — the disclosure mark this app already uses
               (PartnerStatusActions). Only the chevron toggles, so the header
               can hold headings and chips, which a button may not contain. -->
          <UButton
            :icon="openState.identity ? 'i-lucide-chevron-up' : 'i-lucide-chevron-down'"
            :aria-label="openState.identity ? 'Collapse section' : 'Expand section'"
            :aria-expanded="openState.identity"
            color="neutral"
            variant="ghost"
            @click="openState.identity = !openState.identity"
          />
        </div>
        <!-- `:unmount-on-hide="false"`: a collapsed section's fields stay in the
             DOM (hidden), because the issue count walks it for `.app-invalid`. -->
        <UCollapsible v-model:open="openState.identity" :unmount-on-hide="false">
          <template #content>
            <div class="px-5 pb-5">
              <div class="space-y-6">
                <!-- No heading of its own: the panel header already names this group,
                     and a second title beneath it would label the same fields twice.
                     A bare block rather than a <section>, since a section with no
                     accessible name is a landmark nobody can navigate to. -->
                <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
                  <div class="flex flex-col gap-1">
                    <label class="text-xs font-semibold text-surface-700 dark:text-surface-300"
                    >Partner name *</label
                    >
                    <UInput
                      v-model="form.name"
                      :color="errors.name ? 'error' : undefined"
                      :highlight="!!errors.name"
                      placeholder="Al-Birr Foundation"
                    />
                    <small v-if="errors.name" class="text-rose-500">{{ errors.name }}</small>
                  </div>
                  <div class="flex flex-col gap-1">
                    <CatalogueSelect
                      v-model="form.partnerType"
                      catalogue="partnerType"
                      noun="partner type"
                      label="Partner type"
                      required
                      :initial="props.initial?.partnerType"
                      placeholder="Select type"
                      :invalid="!!errors.partnerType"
                      clear
                    />
                    <small v-if="errors.partnerType" class="text-rose-500">{{
                      errors.partnerType
                    }}</small>
                  </div>
                </div>

                <section>
                  <h3
                    class="mb-4 flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400"
                  >
                    <UIcon name="i-lucide-phone" class="text-sm text-primary-500 dark:text-primary-400" />
                    Contact
                  </h3>
                  <div class="grid grid-cols-1 gap-4 md:grid-cols-3">
                    <div class="flex flex-col gap-1">
                      <label class="text-xs font-semibold text-surface-700 dark:text-surface-300"
                      >Organization Email *</label
                      >
                      <UInput
                        v-model="form.email"
                        :color="errors.email ? 'error' : undefined"
                        :highlight="!!errors.email"
                        placeholder="info@albirr.org"
                      />
                      <small v-if="errors.email" class="text-rose-500">{{ errors.email }}</small>
                    </div>
                    <div class="flex flex-col gap-1">
                      <label class="text-xs font-semibold text-surface-700 dark:text-surface-300"
                      >Organization Phone</label
                      >
                      <UInput
                        v-model="form.phone"
                        :color="errors.phone ? 'error' : undefined"
                        :highlight="!!errors.phone"
                        placeholder="+905321234567"
                      />
                      <small v-if="errors.phone" class="text-rose-500">{{ errors.phone }}</small>
                    </div>
                    <div class="flex flex-col gap-1">
                      <label class="text-xs font-semibold text-surface-700 dark:text-surface-300"
                      >Website</label
                      >
                      <UInput
                        v-model="form.website"
                        :color="errors.website ? 'error' : undefined"
                        :highlight="!!errors.website"
                        placeholder="https://albirr.org"
                      />
                      <small v-if="errors.website" class="text-rose-500">{{ errors.website }}</small>
                    </div>
                  </div>
                </section>
              </div>
            </div>
            <div v-if="!isEdit" class="px-[1.125rem] pb-[1.125rem]">
              <div class="flex justify-end">
                <!-- CREATE ONLY. The same submit as the bar at the bottom of the page, and deliberately the same
                     label: two controls that run one request must not read as two different actions. It sits here
                     because this panel is where the only three required fields live — a create no longer has to be
                     completed past the address and the operations before it can be sent.
                     Edit keeps its per-group footer on the panel that ends the group, because there the panel and
                     the write are the same thing. -->
                <UButton
                  type="submit"
                  label="Save Changes"
                  icon="i-lucide-check"
                  :loading="partner.saving"
                />
              </div>
            </div>
          </template>
        </UCollapsible>
      </div>
    </div>

    <div data-form-section="location">
      <div :class="panelClass('location')">
        <div data-panel-header class="flex items-center justify-between gap-2 px-5 py-5">
          <div class="flex flex-1 items-center justify-between gap-3">
            <h2
              class="flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400"
            >
              <UIcon name="i-lucide-map" class="text-sm text-primary-500 dark:text-primary-400" />
              Address and operations
            </h2>
            <!-- Only while collapsed: expanded, the invalid fields are visible
                 where they live and a header tally would just repeat them. -->
            <div class="flex items-center gap-2">
              <AppStatusChip
                v-if="!openState.location && sectionErrors.location"
                tone="danger"
                :label="issueLabel(sectionErrors.location)"
              />
              <!-- Unsaved work has to be visible without opening the panel. The chip is the GROUP's, so it
                   shows on both of the basic panels — they are one write. This one carries the Save button,
                   because the group ends here. -->
              <AppStatusChip v-if="isEdit && dirty.basic" tone="warn" label="Unsaved" />
            </div>
          </div>
          <!-- A chevron rather than plus/minus: plus/minus is the tree-node
               idiom and reads as add/remove, while a chevron shows a region
               opening and closing — the disclosure mark this app already uses
               (PartnerStatusActions). Only the chevron toggles, so the header
               can hold headings and chips, which a button may not contain. -->
          <UButton
            :icon="openState.location ? 'i-lucide-chevron-up' : 'i-lucide-chevron-down'"
            :aria-label="openState.location ? 'Collapse section' : 'Expand section'"
            :aria-expanded="openState.location"
            color="neutral"
            variant="ghost"
            @click="openState.location = !openState.location"
          />
        </div>
        <!-- `:unmount-on-hide="false"`: a collapsed section's fields stay in the
             DOM (hidden), because the issue count walks it for `.app-invalid`. -->
        <UCollapsible v-model:open="openState.location" :unmount-on-hide="false">
          <template #content>
            <div class="px-5 pb-5">
              <div class="space-y-6">
                <section>
                  <h3
                    class="mb-4 flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400"
                  >
                    <UIcon name="i-lucide-map-pin" class="text-sm text-primary-500 dark:text-primary-400" />
                    Address
                  </h3>
                  <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
                    <div class="flex flex-col gap-1">
                      <label class="text-xs font-semibold text-surface-700 dark:text-surface-300"
                      >Line 1</label
                      >
                      <UInput
                        v-model="form.addressLine1"
                        :color="errors.addressLine1 ? 'error' : undefined"
                        :highlight="!!errors.addressLine1"
                        placeholder="12 Al-Hussein Street"
                      />
                      <small v-if="errors.addressLine1" class="text-rose-500">{{
                        errors.addressLine1
                      }}</small>
                    </div>
                    <div class="flex flex-col gap-1">
                      <label class="text-xs font-semibold text-surface-700 dark:text-surface-300"
                      >Line 2</label
                      >
                      <UInput v-model="form.addressLine2" placeholder="Suite 4B" />
                    </div>
                    <!-- COUNTRY BEFORE CITY, and the order is the contract's rather
                         than a layout choice: the city control lists that country's
                         cities, so it cannot be answered first. It used to sit last
                         in this block, after the postal code, which was harmless
                         while the city was free text and is not any more.

                         Parented on the ADDRESS country, not on `form.countries` —
                         the operating-countries multi-select sits a few fields away
                         and is the wrong parent: it says where the partner WORKS,
                         while this pair is the head office. -->
                    <div class="flex flex-col gap-1">
                      <label class="text-xs font-semibold text-surface-700 dark:text-surface-300"
                      >Country</label
                      >
                      <CatalogueQuickAdd catalogue="country" @created="rows => form.addressCountry = rows[0]!.id">
                        <USelectMenu
                          v-model="form.addressCountry"
                          :items="addressCountryOptions"
                          :filter-fields="['name', 'code']"
                          label-key="name"
                          value-key="id"
                          placeholder="Select country"
                          :color="!!errors.addressCountry ? 'error' : undefined"
                          :highlight="!!errors.addressCountry"
                          clear
                        >
                          <template #empty="{ searchTerm }">
                            <CatalogueQuickAddEmpty :search="searchTerm" />
                          </template>
                        </USelectMenu>
                      </CatalogueQuickAdd>
                      <small v-if="errors.addressCountry" class="text-rose-500">{{
                        errors.addressCountry
                      }}</small>
                    </div>
                    <CityPicker
                      v-model:city-id="form.addressCityId"
                      :country-id="form.addressCountry"
                      :initial="props.initial?.address?.city ?? null"
                      :invalid="!!errors.addressCityId"
                    />
                    <div class="flex flex-col gap-1">
                      <label class="text-xs font-semibold text-surface-700 dark:text-surface-300"
                      >State / region</label
                      >
                      <UInput
                        v-model="form.addressState"
                        :color="errors.addressState ? 'error' : undefined"
                        :highlight="!!errors.addressState"
                        placeholder="Amman Governorate"
                      />
                      <small v-if="errors.addressState" class="text-rose-500">{{
                        errors.addressState
                      }}</small>
                    </div>
                    <div class="flex flex-col gap-1">
                      <label class="text-xs font-semibold text-surface-700 dark:text-surface-300"
                      >Postal code</label
                      >
                      <UInput
                        v-model="form.addressPostalCode"
                        :color="errors.addressPostalCode ? 'error' : undefined"
                        :highlight="!!errors.addressPostalCode"
                        placeholder="11118"
                      />
                      <small v-if="errors.addressPostalCode" class="text-rose-500">{{
                        errors.addressPostalCode
                      }}</small>
                    </div>
                  </div>
                </section>

                <section>
                  <h3
                    class="mb-4 flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400"
                  >
                    <UIcon name="i-lucide-globe" class="text-sm text-primary-500 dark:text-primary-400" />
                    Operations
                  </h3>
                  <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
                    <div class="flex flex-col gap-1">
                      <label class="text-xs font-semibold text-surface-700 dark:text-surface-300"
                      >Operating countries</label
                      >
                      <CatalogueQuickAdd catalogue="country" @created="rows => form.countries = [...form.countries, ...rows.map(r => r.id)]">
                        <USelectMenu
                          v-model="form.countries"
                          :items="countryOptions"
                          :filter-fields="['name', 'code']"
                          label-key="name"
                          value-key="id"
                          multiple
                          placeholder="Select countries"
                          :color="!!errors.countries ? 'error' : undefined"
                          :highlight="!!errors.countries"
                        >
                          <template #empty="{ searchTerm }">
                            <CatalogueQuickAddEmpty :search="searchTerm" />
                          </template>
                        </USelectMenu>
                      </CatalogueQuickAdd>
                      <small v-if="errors.countries" class="text-rose-500">{{ errors.countries }}</small>
                    </div>
                    <!-- Beside Operating countries, not under it. The full-width span
                         was there to sit below a Languages picker that shared the row;
                         with languages now derived from the partner's contacts, the
                         second column was empty and this stretched across a gap. -->
                    <div class="flex flex-col gap-1">
                      <CatalogueSelect
                        v-model="form.programAreas"
                        catalogue="programArea"
                        noun="program area"
                        multiple
                        label="Served program areas"
                        :initial="heldProgramAreas"
                        placeholder="Select program areas"
                        :invalid="!!errors.programAreas"
                      />
                      <small v-if="errors.programAreas" class="text-rose-500">{{
                        errors.programAreas
                      }}</small>
                    </div>
                    <!-- Tags ride the profile write, so they sit in this group and
                         its Save. `initial` keeps a retired tag the partner holds
                         selectable: once dropped, the server will not take it back. -->
                    <div class="flex flex-col gap-1 md:col-span-2">
                      <CatalogueSelect
                        v-model="form.tags"
                        catalogue="tag"
                        noun="tag"
                        multiple
                        label="Tags"
                        :initial="props.initial?.tags"
                        placeholder="No tags"
                      />
                    </div>
                  </div>
                </section>
              </div>
            </div>
            <div v-if="isEdit" class="px-[1.125rem] pb-[1.125rem]">
              <div class="flex justify-end">
                <UButton
                  label="Save Changes"
                  icon="i-lucide-check"
                  :disabled="!dirty.basic || !!saving"
                  :loading="saving === 'basic'"
                  @click="saveGroup('basic')"
                />
              </div>
            </div>
          </template>
        </UCollapsible>
      </div>
    </div>

    <div data-form-section="compliance">
      <div :class="panelClass('compliance')">
        <div data-panel-header class="flex items-center justify-between gap-2 px-5 py-5">
          <div class="flex flex-1 items-center justify-between gap-3">
            <h2
              class="flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400"
            >
              <UIcon name="i-lucide-shield" class="text-sm text-primary-500 dark:text-primary-400" />
              Compliance
            </h2>
            <!-- Only while collapsed: expanded, the invalid fields are visible
                 where they live and a header tally would just repeat them. -->
            <div class="flex items-center gap-2">
              <AppStatusChip
                v-if="!openState.compliance && sectionErrors.compliance"
                tone="danger"
                :label="issueLabel(sectionErrors.compliance)"
              />
              <!-- Unsaved work has to be visible without opening the group. -->
              <AppStatusChip v-if="isEdit && dirty.compliance" tone="warn" label="Unsaved" />
            </div>
          </div>
          <!-- A chevron rather than plus/minus: plus/minus is the tree-node
               idiom and reads as add/remove, while a chevron shows a region
               opening and closing — the disclosure mark this app already uses
               (PartnerStatusActions). Only the chevron toggles, so the header
               can hold headings and chips, which a button may not contain. -->
          <UButton
            :icon="openState.compliance ? 'i-lucide-chevron-up' : 'i-lucide-chevron-down'"
            :aria-label="openState.compliance ? 'Collapse section' : 'Expand section'"
            :aria-expanded="openState.compliance"
            color="neutral"
            variant="ghost"
            @click="openState.compliance = !openState.compliance"
          />
        </div>
        <!-- `:unmount-on-hide="false"`: a collapsed section's fields stay in the
             DOM (hidden), because the issue count walks it for `.app-invalid`. -->
        <UCollapsible v-model:open="openState.compliance" :unmount-on-hide="false">
          <template #content>
            <div class="px-5 pb-5">
              <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
                <!--
                  EDIT ONLY. Due diligence is a process somebody works through on a partner that exists, not a fact of
                  registration: asking at create invites a guess, and the create endpoint does not accept the field
                  anyway, so the value would be discarded in silence. The partner is born NotStarted, which is the
                  aggregate's own state for "nobody has started", and the status is set here once somebody has.
                  The field stays in FormState so the edit path and both payload builders are unchanged.
                -->
                <div v-if="isEdit" class="flex flex-col gap-1">
                  <label class="text-xs font-semibold text-surface-700 dark:text-surface-300"
                  >Due diligence status *</label
                  >
                  <USelectMenu
                    v-model="form.dueDiligenceStatus"
                    :items="cat.options('dueDiligenceStatus')"
                    label-key="name"
                    value-key="id"
                    placeholder="Select status"
                    :color="!!errors.dueDiligenceStatus ? 'error' : undefined"
                    :highlight="!!errors.dueDiligenceStatus"
                    clear
                    :search-input="false"
                  />
                  <small v-if="errors.dueDiligenceStatus" class="text-rose-500">{{
                    errors.dueDiligenceStatus
                  }}</small>
                </div>
                <!--
                  EDIT ONLY. A red flag is a judgement, not a registration fact: nobody knows an
                  organisation's red flags at the moment they record its name and address. They arrive later,
                  from due diligence, an audit, or something going wrong. Asking at create invites a guess or a
                  blank left for want of knowing, and both are worse than not asking.

                  The field stays in `FormState` and in both payload builders — only the control is withheld.
                  A partner created here therefore sends `redFlagIds: []`, exactly as it always did when nobody
                  picked any, so nothing about the create contract changes. The compliance write is FULL
                  REPLACE, which is why this is `v-if` on create rather than a removal: withholding the control
                  on the EDIT path would send an empty list and silently clear flags somebody had set.
                -->
                <CatalogueSelect
                  v-if="isEdit"
                  v-model="form.redFlags"
                  catalogue="redFlag"
                  noun="red flag"
                  multiple
                  label="Red flags"
                  :initial="props.initial?.redFlags"
                  placeholder="Select red flags"
                />
                <CatalogueSelect
                  v-model="form.recommendedFor"
                  catalogue="programArea"
                  noun="program area"
                  multiple
                  label="Recommended for"
                  :initial="heldProgramAreas"
                  placeholder="Program areas"
                />
                <CatalogueSelect
                  v-model="form.cautionFor"
                  catalogue="programArea"
                  noun="program area"
                  multiple
                  label="Use caution for"
                  :initial="heldProgramAreas"
                  placeholder="Program areas"
                />
                <CatalogueSelect
                  v-model="form.avoidFor"
                  catalogue="programArea"
                  noun="program area"
                  multiple
                  label="Avoid for"
                  :initial="heldProgramAreas"
                  placeholder="Program areas"
                />
                <div class="flex flex-col gap-1 md:col-span-2">
                  <label class="text-xs font-semibold text-surface-700 dark:text-surface-300"
                  >Recommendation summary</label
                  >
                  <UTextarea
                    v-model="form.recommendationSummary"
                    :rows="3"
                    autoresize
                    placeholder="Strengths, track record, suitability…"
                  />
                </div>
              </div>
            </div>
            <div v-if="isEdit" class="px-[1.125rem] pb-[1.125rem]">
              <div class="flex justify-end">
                <UButton
                  label="Save Changes"
                  icon="i-lucide-check"
                  :disabled="!dirty.compliance || !!saving"
                  :loading="saving === 'compliance'"
                  @click="saveGroup('compliance')"
                />
              </div>
            </div>
          </template>
        </UCollapsible>
      </div>
    </div>

    <div data-form-section="banking">
      <div :class="panelClass('banking')">
        <div data-panel-header class="flex items-center justify-between gap-2 px-5 py-5">
          <div class="flex flex-1 items-center justify-between gap-3">
            <h2
              class="flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400"
            >
              <UIcon name="i-lucide-landmark" class="text-sm text-primary-500 dark:text-primary-400" />
              Banking
            </h2>
            <!-- Only while collapsed: expanded, the invalid fields are visible
                 where they live and a header tally would just repeat them. -->
            <div class="flex items-center gap-2">
              <AppStatusChip
                v-if="!openState.banking && sectionErrors.banking"
                tone="danger"
                :label="issueLabel(sectionErrors.banking)"
              />
              <!-- Unsaved work has to be visible without opening the group. -->
              <AppStatusChip v-if="isEdit && dirty.banking" tone="warn" label="Unsaved" />
            </div>
          </div>
          <!-- A chevron rather than plus/minus: plus/minus is the tree-node
               idiom and reads as add/remove, while a chevron shows a region
               opening and closing — the disclosure mark this app already uses
               (PartnerStatusActions). Only the chevron toggles, so the header
               can hold headings and chips, which a button may not contain. -->
          <UButton
            :icon="openState.banking ? 'i-lucide-chevron-up' : 'i-lucide-chevron-down'"
            :aria-label="openState.banking ? 'Collapse section' : 'Expand section'"
            :aria-expanded="openState.banking"
            color="neutral"
            variant="ghost"
            @click="openState.banking = !openState.banking"
          />
        </div>
        <!-- `:unmount-on-hide="false"`: a collapsed section's fields stay in the
             DOM (hidden), because the issue count walks it for `.app-invalid`. -->
        <UCollapsible v-model:open="openState.banking" :unmount-on-hide="false">
          <template #content>
            <div class="px-5 pb-5">
              <div class="mb-3 flex items-center justify-between">
                <p class="text-[13px] text-surface-500 dark:text-surface-400">
                  {{ bankAccounts.length }} account{{ bankAccounts.length === 1 ? '' : 's' }} added
                </p>
                <UButton
                  color="neutral"
                  variant="outline"
                  label="Add Account"
                  icon="i-lucide-plus"
                  @click="openAdd"
                />
              </div>

              <div v-if="bankAccounts.length" class="space-y-2">
                <div
                  v-for="(account, i) in bankAccounts"
                  :key="i"
                  class="flex items-start justify-between gap-3 border border-surface-200 p-3 dark:border-surface-700"
                >
                  <div class="min-w-0">
                    <p class="text-[13px] font-semibold text-surface-800 dark:text-surface-200">
                      {{ account.bankName }} · {{ account.accountName }}
                    </p>
                    <p class="break-all text-xs text-surface-500 dark:text-surface-400">
                      {{ account.accountNo }} · {{ account.currency }}
                      <span v-if="account.isOfficial"> · official</span>
                    </p>
                  </div>
                  <div class="flex shrink-0 gap-1">
                    <UButton
                      icon="i-lucide-pencil"
                      variant="ghost"
                      square
                      aria-label="Edit"
                      @click="openEdit(i)"
                    />
                    <UButton
                      icon="i-lucide-trash-2"
                      variant="ghost"
                      square
                      color="error"
                      aria-label="Remove"
                      @click="removeAccount(i)"
                    />
                  </div>
                </div>
              </div>
            </div>
            <div v-if="isEdit" class="px-[1.125rem] pb-[1.125rem]">
              <div class="flex justify-end">
                <UButton
                  label="Save Changes"
                  icon="i-lucide-check"
                  :disabled="!dirty.banking || !!saving"
                  :loading="saving === 'banking'"
                  @click="saveGroup('banking')"
                />
              </div>
            </div>
          </template>
        </UCollapsible>
      </div>
    </div>

    <!-- Edit saves per group, in each group's footer, so this bar only leaves
         the page. Create submits everything in one request from either of two
         places — the identity panel's footer, beside the fields that are
         actually required, and here. One request, one label. -->
    <div class="flex items-center justify-end gap-3">
      <UButton
        color="neutral"
        variant="ghost"
        :label="isEdit ? 'Back to partner' : 'Cancel'"
        @click="navigateTo(cancelTo)"
      />
      <UButton
        v-if="!isEdit"
        type="submit"
        label="Save Changes"
        icon="i-lucide-check"
        :loading="partner.saving"
      />
    </div>

    <FormPartnerBankAccountDialog
      v-model:visible="dialogVisible"
      :account="editingAccount"
      @save="onSaveAccount"
    />
  </form>
</template>
