<template>
  <div class="py-6 sm:py-8">
    <!-- Outside the states below, so the page keeps its title and way back when loading fails -->
    <UiCardHeader
      :title="$t('recurring.title')"
      :subtitle="currentGroup?.name"
      size="lg"
      :back-to="`/groups/${groupId}`"
    />

    <div
      v-if="pageLoading"
      class="mt-6"
      role="status"
    >
      <span class="sr-only">{{ $t('recurring.loading') }}</span>
      <UCard :ui="{ body: 'p-0 sm:p-0' }">
        <div class="divide-y divide-default">
          <GroupsExpenseCardSkeleton
            v-for="i in 3"
            :key="i"
          />
        </div>
      </UCard>
    </div>

    <UiEmptyState
      v-else-if="loadError"
      icon="i-lucide-circle-alert"
      :title="$t('groups.unableToLoad')"
    >
      <template #action>
        <UButton
          color="neutral"
          variant="soft"
          @click="retryLoad"
        >
          {{ $t('groups.retry') }}
        </UButton>
      </template>
    </UiEmptyState>

    <div
      v-else
      class="mt-6 space-y-8"
    >
      <RecurringApprovalQueueSection
        v-if="pendingInstances.length > 0"
        :pending-instances="pendingInstances"
        :read-only="!canWrite"
        :is-approving="approvingInstanceId"
        :is-rejecting="rejectingInstanceId"
        :payers="payers"
        :current-user-id="user?.id"
        @approve="openApproveDialog"
        @reject="onReject"
      />

      <section v-if="templates.length">
        <div class="flex flex-wrap items-center justify-between gap-x-3 gap-y-2">
          <div class="min-w-0">
            <h2 class="font-display text-2xl font-semibold tracking-tight text-highlighted">
              {{ $t('recurring.templatesTitle') }}
            </h2>
            <p class="mt-1 text-sm text-toned">
              {{ $t('recurring.subtitle') }}
            </p>
          </div>
          <!-- Approving comes first, so the button steps back while something waits -->
          <UButton
            v-if="canWrite"
            :to="`/groups/${groupId}/recurring/add`"
            icon="i-lucide-plus"
            size="lg"
            :color="pendingInstances.length ? 'neutral' : 'primary'"
            :variant="pendingInstances.length ? 'soft' : 'solid'"
            class="w-full justify-center sm:w-auto"
          >
            {{ $t('recurring.newTemplate') }}
          </UButton>
        </div>
        <!-- Rows run edge to edge, so the panel has no padding of its own -->
        <UCard
          class="mt-3"
          :ui="{ body: 'p-0 sm:p-0' }"
        >
          <ul class="divide-y divide-default">
            <li
              v-for="template in templates"
              :key="template.id"
            >
              <RecurringTemplateCard
                :template="template"
                :read-only="!canWrite"
                :payer-label="payers[template.id]?.label"
                @toggle="value => onToggle(template, value)"
                @edit="goToEdit(template)"
                @delete="confirmDeleteTemplate(template)"
              />
            </li>
          </ul>
        </UCard>
      </section>

      <UiEmptyState
        v-else
        icon="i-lucide-repeat"
        :title="$t('recurring.noTemplates')"
        :subtitle="canWrite ? $t('recurring.noTemplatesSubtitle') : undefined"
      >
        <template
          v-if="canWrite"
          #action
        >
          <UButton
            :to="`/groups/${groupId}/recurring/add`"
            icon="i-lucide-plus"
            size="lg"
          >
            {{ $t('recurring.newTemplate') }}
          </UButton>
        </template>
      </UiEmptyState>
    </div>

    <!-- Approve dialog -->
    <RecurringApproveRecurringDialog
      v-model:open="isApproveDialogOpen"
      :instance="selectedInstance ?? placeholderInstance"
      :group-id="groupId"
      :members="members"
      @approved="onApprove"
      @rejected="onReject"
    />

    <!-- Resume-choice dialog (skip vs backfill) -->
    <RecurringResumeRecurringDialog
      v-model:open="isResumeDialogOpen"
      :template="resumeTemplateChoice ?? placeholderTemplate"
      @resume="onResumeChoice"
      @cancel="onResumeCancel"
    />
  </div>
</template>

<script setup lang="ts">
import type { DeepReadonly } from 'vue'
import type { RecurringPayer } from '~/components/recurring/ApprovalQueueSection.vue'
import type { GroupMember, UserBasicInfo, RecurringExpenseTemplate, RecurringExpenseInstance, ApproveRecurringExpenseInstanceRequest, ResumeStrategy } from '~/types/domain'

const { t } = useI18n()
const route = useRoute()
const groupId = String(route.params.id)

const {
  templates,
  pendingInstances,
  fetchTemplates,
  fetchPendingInstances,
  toggleTemplateActive,
  resumeTemplate,
  deleteTemplate,
  approveInstance,
  rejectInstance,
} = useRecurringExpenses(groupId)

const { user } = useAuth()
const { fetchGroup, currentGroup, fetchGroupMembers } = useGroups()
const { registerPeople, personSlot } = useGroupPeople(groupId)
const { canWrite } = useGroupAccess(groupId)

const pageLoading = ref(true)
const loadError = ref(false)

const approvingInstanceId = ref<string | null>(null)
const rejectingInstanceId = ref<string | null>(null)
const isResuming = ref(false)

const isApproveDialogOpen = ref(false)
const selectedInstance = ref<DeepReadonly<RecurringExpenseInstance> | null>(null)

// The dialog requires an instance prop; render it closed until one is selected
const placeholderInstance = computed<DeepReadonly<RecurringExpenseInstance>>(() => ({
  id: '',
  templateId: '',
  templateTitle: '',
  periodDate: '',
  status: 1,
  amount: 0,
  createdAt: 0,
}))

// --- People ------------------------------------------------------------------

const members = ref<GroupMember[]>([])

const loadMembers = async (): Promise<void> => {
  try {
    members.value = await fetchGroupMembers(groupId) || []
    registerPeople(members.value.map(member => member.userId))
  }
  catch {
    // Error shown via toast; the page works without names
  }
}

// First names are enough to tell people apart, unless two members share one
const memberName = (member: GroupMember): string => {
  const { firstName, lastName } = member.user
  const isShared = members.value.filter(other => other.user.firstName === firstName).length > 1
  return isShared ? `${firstName} ${lastName ?? ''}`.trim() : firstName ?? ''
}

const payers = computed<Record<string, RecurringPayer>>(() => {
  const known: Record<string, RecurringPayer> = {}
  for (const template of templates.value) {
    const member = members.value.find(m => m.userId === template.paidByUserId)
    if (!member) continue
    known[template.id] = {
      user: { ...member.user, id: member.userId } as UserBasicInfo,
      slot: personSlot(member.userId),
      label: member.userId === user.value?.id
        ? t('recurring.youPay')
        : t('recurring.namePays', { name: memberName(member) }),
    }
  }
  return known
})

const retryLoad = async (): Promise<void> => {
  loadError.value = false
  await loadData()
  await restoreLostFocus()
}

const loadData = async (): Promise<void> => {
  pageLoading.value = true
  loadError.value = false
  try {
    await Promise.all([
      fetchGroup(groupId),
      // Paused templates stay visible so users can resume them (with the
      // backfill/skip choice) — the resume flow is unreachable otherwise.
      fetchTemplates(true),
      fetchPendingInstances(),
    ])
  }
  catch {
    loadError.value = true
  }
  finally {
    pageLoading.value = false
  }
}

onMounted(async () => {
  void loadMembers()
  await loadData()
})

// --- Template actions --------------------------------------------------------

const onToggle = async (template: DeepReadonly<RecurringExpenseTemplate>, isActive: boolean): Promise<void> => {
  // Resuming a template with missed occurrences: ask the user whether to skip
  // or backfill them (spec D7). With 0 missed, resume directly via the toggle.
  if (isActive && Number(template.missedCount) > 0) {
    resumeTemplateChoice.value = template
    isResumeDialogOpen.value = true
    return
  }

  try {
    await toggleTemplateActive(template.id, isActive)
  }
  catch {
    // Error shown via toast
  }
}

// --- Resume-choice dialog ----------------------------------------------------

const isResumeDialogOpen = ref(false)
const resumeTemplateChoice = ref<DeepReadonly<RecurringExpenseTemplate> | null>(null)

// The dialog requires a template prop; render it closed until one is selected
const placeholderTemplate = computed<DeepReadonly<RecurringExpenseTemplate>>(() => ({
  id: '',
  groupId: '',
  ownerId: '',
  title: '',
  amount: 0,
  paidByUserId: '',
  recurrenceMode: 1,
  weekdays: 0,
  anchorDate: '',
  isActive: false,
}))

const onResumeChoice = async (strategy: ResumeStrategy): Promise<void> => {
  const templateId = resumeTemplateChoice.value?.id
  isResumeDialogOpen.value = false
  resumeTemplateChoice.value = null
  if (!templateId) return

  isResuming.value = true
  try {
    await resumeTemplate(templateId, strategy)
  }
  catch {
    // Error shown via toast
  }
  finally {
    isResuming.value = false
  }
}

const onResumeCancel = (): void => {
  // Cancel leaves the template paused
  isResumeDialogOpen.value = false
  resumeTemplateChoice.value = null
}

const goToEdit = (template: DeepReadonly<RecurringExpenseTemplate>): void => {
  navigateTo(`/groups/${groupId}/recurring/${template.id}/edit`)
}

const confirmDeleteTemplate = async (template: DeepReadonly<RecurringExpenseTemplate>): Promise<void> => {
  try {
    await deleteTemplate(template.id)
    await restoreLostFocus()
  }
  catch {
    // Error shown via toast
  }
}

// --- Approval actions --------------------------------------------------------

const openApproveDialog = (instanceId: string): void => {
  selectedInstance.value = pendingInstances.value.find(inst => inst.id === instanceId) ?? null
  isApproveDialogOpen.value = !!selectedInstance.value
}

const onApprove = async (instanceId: string, payload: ApproveRecurringExpenseInstanceRequest): Promise<void> => {
  approvingInstanceId.value = instanceId
  try {
    await approveInstance(instanceId, payload)
    isApproveDialogOpen.value = false
    selectedInstance.value = null
    await refreshTemplatePendingCounts()
  }
  catch {
    // Error shown via toast
  }
  finally {
    approvingInstanceId.value = null
    await restoreLostFocus()
  }
}

const onReject = async (instanceId: string): Promise<void> => {
  rejectingInstanceId.value = instanceId
  try {
    await rejectInstance(instanceId)
    isApproveDialogOpen.value = false
    selectedInstance.value = null
    await refreshTemplatePendingCounts()
  }
  catch {
    // Error shown via toast
  }
  finally {
    rejectingInstanceId.value = null
    await restoreLostFocus()
  }
}

// The queue list updates optimistically via the composable, but each template's
// pendingCount badge lives on the template record — refresh to keep both in sync.
const refreshTemplatePendingCounts = async (): Promise<void> => {
  await fetchTemplates(true).catch(() => {})
}

useHead({
  title: computed(() => currentGroup.value?.name
    ? t('recurring.titleForGroup', { name: currentGroup.value.name })
    : t('recurring.title')),
})

definePageMeta({
  middleware: 'auth',
})
</script>
