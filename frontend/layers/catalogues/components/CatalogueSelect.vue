<script setup lang="ts">
/**
 * CatalogueSelect — a form field that picks from a name-only catalogue and, for catalogue managers, CREATES a
 * missing row right in the field (`useInlineCatalogueCreate`).
 *
 * A COMPONENT, NOT INLINE MARKUP, because every field needs its OWN search text and create state. One shared
 * composable instance would hand a new row to whichever field its callback happened to close over — the bug the
 * ruma `TagsField` exists to avoid.
 *
 * THE CREATE ITEM is `{ when: 'always', position: 'bottom' }`:
 *   - `always`, because Nuxt UI's default (`true` = `when: 'empty'`) only offers it when NOTHING matches — typing
 *     "Edu" next to "Education" could never create "Edu";
 *   - `bottom`, because Enter activates the first highlighted item, and at the top that is the create item — a typo
 *     would become a catalogue row instead of selecting the existing match.
 * It is withheld while a create runs (the menu has no per-item disable), and labelled with the CANONICAL name — the
 * one that will actually be sent.
 *
 * TWO TYPED BRANCHES, single and multiple, rather than one menu with a dynamic `:multiple`: `UInputMenu` types its
 * model from a STATIC `multiple`, and a generic wrapper cannot satisfy it without casts. The shared props ride one
 * `v-bind` object, so the branches cannot drift.
 *
 * MULTIPLE VALUES ARE CHIPS inside the input. `UInputMenu` has no `#default` slot, so `USelectMenu`'s comma list and
 * `AppMultiSelectValue`'s "N selected" collapse cannot be reproduced here. Accepted on 2026-11-30.
 *
 * The caller loads the catalogue (`cat.ensureLoaded([...])`); this only reads it. Callers without
 * `srm:catalogues.manage` get the same control without the create item.
 */
import { canonical } from '~~/layers/catalogues/utils/catalogue-name'
import {
  useInlineCatalogueCreate,
  type InlineCreatableKey,
} from '~~/layers/catalogues/composables/useInlineCatalogueCreate'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'

type HeldRef = { id: string, name: string }

const props = withDefaults(defineProps<{
  catalogue: InlineCreatableKey
  /** Lower-case name for one row, used in messages ("tag", "task type"). Defaults to the catalogue key. */
  noun?: string
  multiple?: boolean
  /** The `{ id, name }` refs the record already holds, so a since-retired value still shows by name. */
  initial?: HeldRef | HeldRef[] | null
  label?: string
  id?: string
  placeholder?: string
  /** Set by the form after a failed submit. The create error never sets it. */
  invalid?: boolean
  disabled?: boolean
  /** Offer the menu's clear button. Off by default, and a locked field should leave it off. */
  clear?: boolean
  required?: boolean
}>(), {
  noun: undefined,
  multiple: false,
  initial: null,
  label: undefined,
  id: undefined,
  placeholder: undefined,
  invalid: false,
  disabled: false,
  clear: false,
  required: false,
})

/** `string | null` for a single field, `string[]` for a multiple one. */
const model = defineModel<string | string[] | null>()
const multiModel = computed<string[]>({
  get: () => (Array.isArray(model.value) ? model.value : []),
  set: (ids) => { model.value = ids },
})
const singleModel = computed<string | undefined>({
  get: () => (typeof model.value === 'string' ? model.value : undefined),
  set: (id) => { model.value = id ?? null },
})

const cat = useCataloguesStore()
const inline = useInlineCatalogueCreate(props.catalogue, props.noun ?? props.catalogue)

const fallbackId = useId()
const inputId = computed(() => props.id ?? fallbackId)
const errorId = computed(() => `${inputId.value}-create-error`)

const search = ref('')
const options = computed(() => cat.optionsWith(props.catalogue, props.initial))
const createItem = computed(() =>
  inline.offersCreate(search.value) ? { when: 'always' as const, position: 'bottom' as const } : false)

/** Everything both branches pass `UInputMenu` — one object, so single and multiple cannot drift. */
const menu = computed(() => ({
  id: inputId.value,
  items: options.value,
  labelKey: 'name' as const,
  valueKey: 'id' as const,
  placeholder: props.placeholder,
  disabled: props.disabled,
  clear: props.clear,
  loading: inline.creating.value,
  color: props.invalid ? ('error' as const) : undefined,
  highlight: props.invalid,
  openOnClick: options.value.length > 0,
  createItem: createItem.value,
  'aria-describedby': inline.error.value ? errorId.value : undefined,
}))

async function onCreate(term: string) {
  const id = await inline.create(term)
  // A late answer after unmount writes nothing: Vue drops `emit` from an unmounted instance (covered by a test).
  if (!id) return
  if (props.multiple) {
    if (!multiModel.value.includes(id)) multiModel.value = [...multiModel.value, id]
  }
  else {
    singleModel.value = id
  }
  search.value = ''
}
</script>

<template>
  <div class="flex flex-col gap-1">
    <label v-if="label" :for="inputId" class="text-xs font-semibold text-surface-700 dark:text-surface-300">
      {{ label }}<span v-if="required"> *</span>
    </label>
    <UInputMenu
      v-if="multiple"
      v-model="multiModel"
      v-model:search-term="search"
      v-bind="menu"
      multiple
      class="w-full"
      @create="onCreate"
    >
      <template #create-item-label="{ item }">
        Create "{{ canonical(String(item)) }}"
      </template>
    </UInputMenu>
    <UInputMenu
      v-else
      v-model="singleModel"
      v-model:search-term="search"
      v-bind="menu"
      class="w-full"
      @create="onCreate"
    >
      <template #create-item-label="{ item }">
        Create "{{ canonical(String(item)) }}"
      </template>
    </UInputMenu>
    <small v-if="inline.error.value" :id="errorId" role="alert" class="text-rose-500">{{ inline.error.value }}</small>
  </div>
</template>
