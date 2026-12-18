<script setup lang="ts">
/**
 * PartnerFilterPicker — one filter field on a phone, full screen.
 *
 * The sheet lists each long field as a row; tapping it opens this over
 * everything, so a list of countries gets the whole height and a thumb-sized
 * row per option instead of a dropdown squeezed under the keyboard.
 *
 * A pick goes straight to `modelValue` — the caller binds it to the sheet's
 * draft, which is already the buffer that Apply commits. So there is no
 * Cancel here: Done (multiple) or the pick itself (single) just closes.
 *
 * Single: tapping the picked value again clears it, the same toggle the
 * sheet's chips use.
 */
interface Option { id: string, name: string }

const props = withDefaults(defineProps<{
  title: string
  items: Option[]
  multiple?: boolean
  /** A search field above the list — for the catalogues that grow. */
  searchable?: boolean
}>(), { multiple: false, searchable: false })

const open = defineModel<boolean>('open', { default: false })
const model = defineModel<string | string[] | null>({ default: null })

const query = ref('')
watch(open, (isOpen) => {
  if (isOpen) query.value = ''
})

const shown = computed(() => {
  const q = query.value.trim().toLowerCase()
  return q ? props.items.filter((o) => o.name.toLowerCase().includes(q)) : props.items
})

function isPicked(id: string): boolean {
  return Array.isArray(model.value) ? model.value.includes(id) : model.value === id
}

function pick(id: string) {
  if (props.multiple) {
    const current = Array.isArray(model.value) ? model.value : []
    model.value = current.includes(id) ? current.filter((x) => x !== id) : [...current, id]
    return
  }
  model.value = model.value === id ? null : id
  open.value = false
}
</script>

<template>
  <UModal v-model:open="open" :title="title" fullscreen>
    <template #body>
      <div class="flex flex-col">
        <UInput
          v-if="searchable"
          v-model="query"
          data-test="picker-search"
          icon="i-lucide-search"
          :placeholder="`Search ${title.toLowerCase()}…`"
          size="lg"
          class="mb-2 w-full"
          :aria-label="`Search ${title.toLowerCase()}`"
        />
        <div :role="multiple ? 'group' : 'radiogroup'" :aria-label="title">
          <button
            v-for="o in shown"
            :key="o.id"
            type="button"
            data-test="picker-option"
            :role="multiple ? 'checkbox' : 'radio'"
            :aria-checked="isPicked(o.id)"
            class="flex min-h-13 w-full items-center gap-3 border-b border-surface-200 text-left text-[15px] font-medium text-surface-900 dark:border-surface-700 dark:text-surface-50"
            @click="pick(o.id)"
          >
            <span class="min-w-0 flex-1 truncate">{{ o.name }}</span>
            <UIcon
              v-if="isPicked(o.id)"
              name="i-lucide-check"
              class="size-5 shrink-0 text-primary-600 dark:text-primary-400"
              aria-hidden="true"
            />
          </button>
          <p v-if="!shown.length" class="py-6 text-center text-sm text-surface-500">
            No {{ title.toLowerCase() }} matches “{{ query }}”
          </p>
        </div>
      </div>
    </template>

    <template v-if="multiple" #footer>
      <UButton data-test="picker-done" block size="lg" label="Done" @click="open = false" />
    </template>
  </UModal>
</template>
