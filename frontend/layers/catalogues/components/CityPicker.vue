<script setup lang="ts">
/**
 * CityPicker — selects a city from the cities of ONE country.
 *
 * THE FIRST DEPENDENT CONTROL IN THIS APP. Every other picker reads a list that
 * exists independently of the rest of the form; this one cannot be answered
 * until the country beside it has been. That is the API's shape, not a
 * preference: cities are parented under country, and a city of another country
 * is refused with a 400 naming the city field.
 *
 * COUNTRY-SCOPED FETCH, NOT A GLOBAL LIST FILTERED HERE. `GET /countries/{id}/
 * cities` returns that country's ACTIVE cities. Loading every city and
 * narrowing in the browser would work in a demo and fail on a real catalogue —
 * which is exactly why the ADMIN list refuses to run without a country too.
 *
 * IT READS ON `srm.access`, the form permission, not a catalogue permission. An
 * ordinary user filling in an address holds no catalogue rights and must still
 * be able to name their city. The fetch uses the `soft` forbidden policy for
 * the same reason `UserPicker` does: a stale-grant 403 must toast rather than
 * navigate away and destroy the draft around it.
 *
 * CHANGING THE COUNTRY CLEARS THE CITY, and that is not tidiness. A city of the
 * previous country is refused, so leaving it selected produces a form that
 * looks complete, cannot be submitted, and blames a field the user never
 * touched.
 *
 * The seed mirrors the read/write asymmetry the rest of the app already
 * carries: `initial` is the `{ id, name }` the record embeds, so a city since
 * RETIRED still displays by name instead of vanishing from a control that only
 * lists active rows. Same problem `optionsWith` solves for the flat catalogues,
 * solved here against a per-country fetch.
 *
 * A CATALOGUE MANAGER CREATES A MISSING CITY IN PLACE (2026-11-30), through the same flow as `CatalogueSelect` —
 * `useInlineCreate`, bound here to the per-country routes, so the two cannot drift: a name the country already has is
 * selected instead of posted, and one it RETIRED is restored only after the user confirms. "Create" sits at the
 * BOTTOM so Enter keeps selecting an existing match, and is offered only under a chosen country — a city has no
 * meaning without its parent — and only with `srm:catalogues.manage`, the permission the nested POST enforces. If the
 * country changes while a create runs, the answer is dropped: the new city belongs to the old country. Retiring is
 * not offered here; that stays in System Settings.
 */
import type { CatalogueItem } from '~~/layers/shared/types/catalogue'
import type { CatalogueRow } from '~~/layers/catalogues/types/catalogue-admin'
import { CITY_ROUTES } from '~~/layers/catalogues/constants/city-routes'
import { curatedByKey } from '~~/layers/catalogues/constants/catalogue-registry'
import { INLINE_WRITE, useInlineCreate } from '~~/layers/catalogues/composables/useInlineCreate'
import { canonical } from '~~/layers/catalogues/utils/catalogue-name'
import { fullReplaceBody } from '~~/layers/catalogues/utils/full-replace-body'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

const cityId = defineModel<string | null | undefined>('cityId')

const props = withDefaults(
  defineProps<{
    /** The chosen country. Null or empty means nothing can be offered yet. */
    countryId?: string | null
    /** The `{ id, name }` the record embeds, so a retired city still shows. */
    initial?: CatalogueItem | null
    label?: string
    /** The input's id, for a caller's own `for` / `aria-*`. Falls back to a generated one. */
    id?: string
    required?: boolean
    /** Set by the form after a failed submit; drives `.app-invalid`. */
    invalid?: boolean
  }>(),
  { countryId: null, initial: null, label: 'City', id: undefined, required: false, invalid: false },
)

const items = ref<CatalogueItem[]>([])
const loading = ref(false)
/**
 * The country whose cities `items` holds, set only once its read has come back. Until then the list is not an
 * answer: a held city missing from it is merely not loaded yet, not retired.
 */
const loadedFor = ref<string | null>(null)

/**
 * Guards against out-of-order responses. Changing the country twice quickly is
 * two in-flight reads, and the slower one must not land last and offer the
 * wrong country's cities.
 */
let requestToken = 0

async function load(countryId: string | null | undefined) {
  if (!countryId) {
    items.value = []
    loadedFor.value = null
    return
  }
  const token = ++requestToken
  loading.value = true
  try {
    const api = useApi()
    const rows = await api.get<CatalogueItem[]>(
      CITY_ROUTES.byCountry(countryId),
      undefined,
      { forbidden: 'soft' },
    )
    if (token !== requestToken) return
    items.value = rows
    loadedFor.value = countryId
  }
  catch {
    // `useApi` has surfaced it. An empty list is the honest fallback: the
    // control says the country has no cities recorded, which is also what an
    // unknown country legitimately answers.
    if (token === requestToken) items.value = []
  }
  finally {
    if (token === requestToken) loading.value = false
  }
}

/**
 * The offered rows, plus the held one when the fetch does not carry it.
 *
 * A city retired after it was chosen is absent from the active list, and
 * dropping it would silently clear a field the user never edited on a form
 * they opened to change something else.
 *
 * "(retired)" only once the country's list has ARRIVED and lacks it. Before
 * that the held city is simply not loaded yet, and is named plainly: the input
 * menu writes the label into its text when the value is set and does not
 * rewrite it when the list lands, so a premature "(retired)" would stay on an
 * active city for good.
 */
const options = computed<CatalogueItem[]>(() => {
  const held = props.initial
  if (!held || items.value.some((c) => c.id === held.id)) return items.value
  const confirmedGone = loadedFor.value !== null && loadedFor.value === props.countryId
  return [...items.value, confirmedGone ? { ...held, name: `${held.name} (retired)` } : held]
})

const disabled = computed(() => !props.countryId)

/** `UInputMenu` types a single value as `string | undefined`; the form holds `null` for "none". */
const model = computed<string | undefined>({
  get: () => cityId.value ?? undefined,
  set: (id) => { cityId.value = id ?? null },
})

const fallbackId = useId()
const inputId = computed(() => props.id ?? fallbackId)
const errorId = computed(() => `${inputId.value}-create-error`)

/** The country a create was started under; the flow stops if the picker has moved on from it. */
let createFor: string | null = null
const { hasPermission } = useMyAccess()
const inline = useInlineCreate({
  noun: 'city',
  nameMax: curatedByKey('city')?.nameMax ?? 120,
  canCreate: computed(() => !!props.countryId && hasPermission(srmPerm('catalogues', 'manage'))),
  active: () => items.value,
  post: (name) => useApi().post(CITY_ROUTES.create(createFor!), [{ name }], INLINE_WRITE),
  refetch: () => load(createFor),
  listAll: () => useApi().get<CatalogueRow[]>(CITY_ROUTES.list(createFor!), undefined, INLINE_WRITE),
  restore: (row) => useApi().put(
    CITY_ROUTES.update(row.id),
    fullReplaceBody(row, true) as unknown as Record<string, unknown>,
    INLINE_WRITE,
  ),
  stale: () => props.countryId !== createFor,
})

const search = ref('')
const createItem = computed(() =>
  inline.offersCreate(search.value) ? { when: 'always' as const, position: 'bottom' as const } : false)

async function onCreate(term: string) {
  createFor = props.countryId
  const id = await inline.create(term)
  if (!id) return
  cityId.value = id
  search.value = ''
}

watch(
  () => props.countryId,
  (next, previous) => {
    void load(next)
    // Only on a real change, so seeding the form does not wipe the city it
    // just loaded.
    if (previous !== undefined && next !== previous) cityId.value = null
  },
  { immediate: true },
)
</script>

<template>
  <div class="flex flex-col gap-1">
    <label :for="inputId" class="text-xs font-semibold text-surface-700 dark:text-surface-300">
      {{ label }}<span v-if="required"> *</span>
    </label>
    <!-- No clear button while disabled or loading, as on PrimeVue's Select;
         Nuxt UI would still offer one (and hide the spinner behind it). -->
    <UInputMenu
      :id="inputId"
      v-model="model"
      v-model:search-term="search"
      :items="options"
      label-key="name"
      value-key="id"
      :disabled="disabled"
      :loading="loading || inline.creating.value"
      :color="invalid ? 'error' : undefined"
      :highlight="invalid"
      :placeholder="disabled ? 'Choose a country first' : 'Select a city'"
      :clear="!disabled && !loading"
      :open-on-click="options.length > 0"
      :create-item="createItem"
      :aria-describedby="inline.error.value ? errorId : undefined"
      class="w-full"
      @create="onCreate"
    >
      <template #create-item-label="{ item }">
        Create "{{ canonical(String(item)) }}"
      </template>
    </UInputMenu>
    <small v-if="inline.error.value" :id="errorId" role="alert" class="text-rose-500">{{ inline.error.value }}</small>
    <!-- Three different silences, told apart. A disabled control that just
         looks empty reads as an empty catalogue, which is the one thing none of
         these means. -->
    <small v-else-if="disabled" class="text-2xs text-surface-400">
      Pick the country first — cities are listed per country.
    </small>
    <small v-else-if="!loading && !options.length" class="text-2xs text-surface-400">
      No cities recorded for this country yet.<template v-if="inline.canCreate.value"> Type a name to add one.</template>
    </small>
  </div>
</template>
