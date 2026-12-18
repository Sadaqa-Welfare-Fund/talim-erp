<script setup lang="ts">
/**
 * ContactRoleLine — the subtitle under a contact's name: the role at the
 * partner, the partner a link of its own.
 *
 * One line with one briefcase by default ("Programme Manager at Al-Noor"). On
 * a phone (`stacked`) the role and the partner take a line each, each with its
 * own icon, so neither is cut short to fit beside the other.
 *
 * The partner link stops its click: inside a row that opens the contact, it
 * must open the partner instead, and sits above a stretched row link.
 */
import type { Contact } from '~~/layers/contacts/types/contact'

defineProps<{
  contact: Pick<Contact, 'jobTitle' | 'partner'>
  stacked?: boolean
}>()

const linkClass = 'relative z-10 truncate font-medium text-primary-600 hover:underline dark:text-primary-400'
</script>

<template>
  <div
    v-if="stacked"
    data-test="contact-subtitle"
    class="flex min-w-0 flex-col gap-0.5 text-[13px] leading-tight text-surface-500 dark:text-surface-400"
  >
    <span v-if="contact.jobTitle" class="flex min-w-0 items-center gap-1.5">
      <UIcon name="i-lucide-briefcase" data-test="contact-role-icon" class="size-3.5 shrink-0 text-surface-400" aria-label="Role" role="img" />
      <span class="truncate">{{ contact.jobTitle }}</span>
    </span>
    <span v-if="contact.partner" class="flex min-w-0 items-center gap-1.5">
      <UIcon name="i-lucide-building-2" data-test="contact-partner-icon" class="size-3.5 shrink-0 text-surface-400" aria-label="Partner" role="img" />
      <NuxtLink :to="`/partners/${contact.partner.id}`" :class="linkClass" @click.stop>{{ contact.partner.name }}</NuxtLink>
    </span>
    <span v-if="!contact.jobTitle && !contact.partner" class="italic">No role or partner on file</span>
  </div>

  <p
    v-else
    data-test="contact-subtitle"
    class="flex min-w-0 items-center gap-1.5 text-xs text-surface-500 dark:text-surface-400"
  >
    <UIcon name="i-lucide-briefcase" data-test="contact-role-icon" class="size-3.5 shrink-0 text-surface-400" aria-hidden="true" />
    <span class="min-w-0 truncate">
      <template v-if="contact.jobTitle">{{ contact.jobTitle }}</template>
      <template v-if="contact.jobTitle && contact.partner"> at </template>
      <NuxtLink v-if="contact.partner" :to="`/partners/${contact.partner.id}`" :class="linkClass" @click.stop>{{ contact.partner.name }}</NuxtLink>
      <span v-if="!contact.jobTitle && !contact.partner" class="italic">No role or partner on file</span>
    </span>
  </p>
</template>
