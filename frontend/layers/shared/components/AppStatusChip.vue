<script setup lang="ts">
/**
 * AppStatusChip — a domain value printed as a soft badge, the way talim
 * prints status in its tables (`UBadge variant="soft"`): a square tag with a
 * light tint of its colour and the label in that colour. Ledger's square marks
 * stay for what talim uses them for — attention and severity panels — not for
 * a status column.
 *
 * TWO COLOUR AXES, and picking the wrong one is the mistake to avoid:
 *
 *   `tone`   SEMANTIC. The value has a bad option and this judges it —
 *            status, priority, risk. Maps onto Nuxt UI's colours:
 *            danger → error, warn → warning, success, info, primary, and
 *            neutral "for the record".
 *
 *   `accent` CATEGORICAL. The value judges nothing and the colour says which
 *            MODULE it belongs to — tags, types, languages. Pass the classes
 *            from the theme's `entity` palette (tint + ink); they paint the
 *            badge instead of a tone.
 *
 * The test is whether the value has a bad option. "Cancelled" does; "Turkish"
 * does not.
 *
 * Example:
 *   <AppStatusChip label="Active" tone="success" />
 *   <AppStatusChip label="Draft" />                      // neutral
 *   <AppStatusChip label="Donor" :accent="entity.contact" />
 */
type Tone = 'primary' | 'success' | 'warn' | 'danger' | 'info' | 'neutral'
type BadgeColor = 'primary' | 'success' | 'warning' | 'error' | 'info' | 'neutral'

interface Props {
  label: string
  tone?: Tone
  /**
   * Categorical colour, overriding `tone` — Tailwind classes from the theme's
   * `entity` palette, applied to the badge. See the two-axis note above.
   */
  accent?: string
  /**
   * Optional Iconify name rendered before the label.
   *
   * Exists for surfaces where the chip carries a JUDGEMENT rather than naming a
   * value — an overdue count, a delayed count — and colour alone must not be the
   * signal. A chip that merely labels a status leaves it unset.
   */
  icon?: string
}

const props = withDefaults(defineProps<Props>(), {
  tone: 'neutral',
  accent: undefined,
  icon: undefined,
})

const TONE_COLOR: Record<Tone, BadgeColor> = {
  primary: 'primary',
  success: 'success',
  warn: 'warning',
  danger: 'error',
  info: 'info',
  neutral: 'neutral',
}

// An accent paints the badge itself, so the tone's colour steps aside.
const color = computed<BadgeColor>(() => (props.accent ? 'neutral' : TONE_COLOR[props.tone]))
</script>

<template>
  <UBadge
    :label="label"
    :icon="icon"
    :color="color"
    variant="soft"
    class="whitespace-nowrap"
    :class="accent"
  />
</template>
