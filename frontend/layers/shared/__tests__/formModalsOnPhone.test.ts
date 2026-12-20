// @vitest-environment nuxt
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { ref, type Component } from 'vue'

// Every create/edit modal opened from a partner's tabs behaves alike on a
// phone: full screen, the confirm pinned to the bottom across the width, no
// Cancel next to it (the header's close button dismisses). Wider screens keep
// the centred dialog with Cancel.

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({
  get: vi.fn().mockResolvedValue({ items: [], totalCount: 0 }),
  post: vi.fn(),
  put: vi.fn(),
  del: vi.fn(),
}))
mockNuxtImport('useAppToast', () => () => ({ success: vi.fn(), error: vi.fn() }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true, id: ref('u1'), displayName: ref('Ana Silva') }))

const screen = vi.hoisted(() => ({ phone: false }))
mockNuxtImport('useMediaQuery', () => (q: string) => ref(q.includes('767') ? screen.phone : false))

import ContactCreateModal from '~~/layers/contacts/components/ContactCreateModal.vue'
import ProjectCreateModal from '~~/layers/projects/components/ProjectCreateModal.vue'
import TaskCreateModal from '~~/layers/tasks/components/TaskCreateModal.vue'
import NoteCreateModal from '~~/layers/notes/components/NoteCreateModal.vue'
import DocumentUploadModal from '~~/layers/documents/components/DocumentUploadModal.vue'
import PartnerComplianceModal from '~~/layers/partners/components/PartnerComplianceModal.vue'
import TaskEditModal from '~~/layers/tasks/components/TaskEditModal.vue'
import DocumentEditModal from '~~/layers/documents/components/DocumentEditModal.vue'
import PartnerBankAccountDialog from '~~/layers/partners/components/form/PartnerBankAccountDialog.vue'
import CatalogueRowModal from '~~/layers/catalogues/components/CatalogueRowModal.vue'
import { ModalStub } from '~~/tests/helpers/modal-stub'

const ref_ = (id: string, name: string) => ({ id, name, code: null })

const partner = {
  id: 'p1',
  name: 'Crescent Relief Foundation',
  partnerType: ref_('t-ngo', 'NGO'),
  status: ref_('Active', 'Active'),
  riskLevel: ref_('High', 'High'),
  dueDiligenceStatus: ref_('NotStarted', 'Not Started'),
  address: null,
  countries: [],
  languages: [],
  servedProgramAreas: [],
  programAreaJudgements: [],
  tags: [],
  redFlags: [],
  bankAccounts: [],
}

const task = {
  id: 't1',
  title: 'Visit site',
  description: null,
  taskType: ref_('tt1', 'Visit'),
  priority: ref_('Normal', 'Normal'),
  status: ref_('Open', 'Open'),
  dueDate: null,
  assigneeUserId: null,
  projectId: 'pr1',
  campaignId: null,
  contactId: null,
  partnerId: null,
  tags: [],
}

const document = {
  id: 'd1',
  title: 'MoU',
  documentType: ref_('dt1', 'Agreement'),
  description: null,
  tags: [],
}

const CASES: [string, Component, Record<string, unknown>, string][] = [
  ['ContactCreateModal', ContactCreateModal, { visible: true, partnerId: 'p1', partnerName: 'Acme' }, 'Create Contact'],
  ['ProjectCreateModal', ProjectCreateModal, { visible: true, partnerId: 'p1', partnerName: 'Acme' }, 'Create Project'],
  ['TaskCreateModal', TaskCreateModal, { visible: true, projectId: 'pr1', projectName: 'Wells' }, 'Create Task'],
  ['NoteCreateModal', NoteCreateModal, { visible: true, ownerKind: 'partner', ownerId: 'p1', ownerName: 'Acme' }, 'Add Note'],
  ['DocumentUploadModal', DocumentUploadModal, { visible: true, ownerKind: 'partner', ownerId: 'p1', ownerName: 'Acme' }, 'Upload'],
  ['PartnerComplianceModal', PartnerComplianceModal, { visible: true, partner }, 'Save Compliance'],
  ['TaskEditModal', TaskEditModal, { visible: true, task }, 'Save changes'],
  ['DocumentEditModal', DocumentEditModal, { visible: true, document }, 'Save Changes'],
  ['PartnerBankAccountDialog', PartnerBankAccountDialog, { visible: true, account: null }, 'Save Account'],
  ['CatalogueRowModal', CatalogueRowModal, { visible: true, catalogue: { label: 'Tags', shape: 'name', nameMax: 60, nameIsUnique: true }, initialName: 'Urgent' }, 'Add'],
]

async function mountModal(component: Component, props: Record<string, unknown>) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const w = await mountSuspended(component, {
    props,
    global: { plugins: [pinia], stubs: { UModal: ModalStub } },
  })
  await flushPromises()
  return w
}

function buttons(w: VueWrapper) {
  return w.findAll('button[data-slot="base"]')
}

beforeEach(() => {
  screen.phone = false
})

describe.each(CASES)('%s', (_name, component, props, confirm) => {
  it('opens full screen on a phone, confirm pinned full width, no Cancel', async () => {
    screen.phone = true
    const w = await mountModal(component, props)

    expect(w.findComponent(ModalStub).attributes('fullscreen')).toBe('true')
    const button = buttons(w).find((b) => b.text() === confirm)!
    expect(button.classes()).toContain('w-full')
    expect(buttons(w).map((b) => b.text())).not.toContain('Cancel')
  })

  it('stays a centred dialog with Cancel on wider screens', async () => {
    const w = await mountModal(component, props)

    expect(w.findComponent(ModalStub).attributes('fullscreen')).toBe('false')
    expect(buttons(w).map((b) => b.text())).toContain('Cancel')
  })
})
