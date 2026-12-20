import { defineComponent, h } from 'vue'

/**
 * A stand-in for Nuxt UI's `<UModal>` that renders its `body` and `footer`
 * slots inline, where `find` can reach them — the real modal portals them to
 * `document.body`. Like the real modal, it renders them only while `open`, so
 * a test cannot pass against content a closed modal would not show. It keeps the one lifecycle hook the create/edit modals
 * depend on: `enter` fires as the modal opens, which is what (re)seeds their
 * forms. Mounted open, it fires on mount; a test simulating a reopen emits it.
 *
 * `PartnerBankAccountDialog.test.ts` covers the real modal's open/close rules.
 */
export const ModalStub = defineComponent({
  name: 'UModal',
  props: { open: { type: Boolean, default: false }, title: { type: String, default: undefined } },
  emits: ['enter', 'update:open'],
  mounted() {
    this.$emit('enter')
  },
  setup: (props, { slots }) => () => h('div', props.open ? [slots.body?.(), slots.footer?.()] : []),
})
