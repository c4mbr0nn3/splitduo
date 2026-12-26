<template>
  <div class="flex flex-col items-center py-6 sm:py-8">
    <UiLoadingSpinner
      v-if="isLoading"
      :text="$t('settle.loading')"
    />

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

    <GroupsReadOnlyGate
      v-else
      :group-id="groupId"
    >
      <div class="w-full max-w-2xl">
        <UiCardHeader
          :title="title"
          :subtitle="subtitle"
          :back-to="`/groups/${groupId}/settle`"
          size="lg"
          class="mb-6"
        />
        <UCard>
          <GroupsSettlementForm
            :group-id="groupId"
            :is-alias-mode="isAliasMode"
            :members="members"
            :aliases="aliases"
            :current-user-id="currentUserId"
            :prefill="prefill"
            :loading="isSubmitting"
            @submit="onSubmit"
            @cancel="onCancel"
          />
        </UCard>
      </div>
    </GroupsReadOnlyGate>
  </div>
</template>

<script setup lang="ts">
import type { CreateSettlementRequest, GroupMember } from '~/types/domain'

definePageMeta({
  middleware: 'auth',
})

const route = useRoute()
const groupId = String(route.params.id)
const { t } = useI18n()
const { user } = useAuth()
const { createSettlement } = useSettlements(groupId)
const { isAliasMode, group, fetchGroup } = useBalances(groupId)
const { fetchGroupMembers } = useGroups()
const { aliases, fetchAliases } = useAliases()
const { registerPeople } = useGroupPeople(groupId)

// Query params are optional prefill only — no validation/redirect when missing.
const prefill = computed(() => ({
  from: typeof route.query.from === 'string' ? route.query.from : undefined,
  to: typeof route.query.to === 'string' ? route.query.to : undefined,
  fromAlias: typeof route.query.fromAlias === 'string' ? route.query.fromAlias : undefined,
  toAlias: typeof route.query.toAlias === 'string' ? route.query.toAlias : undefined,
  amount: Number(route.query.amount) || undefined,
}))

// Without a prefill there is nothing to confirm yet: the form starts empty
const isPrefilled = computed(() => Object.values(prefill.value).some(Boolean))
const title = computed(() => isPrefilled.value ? t('settle.confirmTitle') : t('settle.recordSettlement'))
const subtitle = computed(() => {
  const instruction = isPrefilled.value ? t('settle.confirmSubtitle') : t('settle.recordSubtitle')
  return [group.value?.name, instruction].filter(Boolean).join(' · ')
})

const currentUserId = computed(() => user.value?.id || '')

const members = ref<GroupMember[]>([])

const isLoading = ref(true)
const loadError = ref(false)
const isSubmitting = ref(false)

const retryLoad = async () => {
  loadError.value = false
  isLoading.value = true
  await loadData()
  await restoreLostFocus()
}

const loadData = async () => {
  try {
    await fetchGroup(groupId)
    if (isAliasMode.value) {
      await fetchAliases(groupId)
      // A settlement needs finished subgroups, and those cover every member
      registerPeople(aliases.value.flatMap(alias => alias.members ?? []).flatMap(member => member.id ?? []))
    }
    else {
      members.value = (await fetchGroupMembers(groupId)) ?? []
      registerPeople(members.value.map(member => member.userId))
    }
  }
  catch {
    loadError.value = true
  }
  finally {
    isLoading.value = false
  }
}

onMounted(async () => {
  await loadData()
})

const onSubmit = async (payload: CreateSettlementRequest) => {
  isSubmitting.value = true
  try {
    await createSettlement(payload)
    await navigateTo(`/groups/${groupId}/settle`)
  }
  catch {
    // Toasts handled by the composable — stay on the page.
  }
  finally {
    isSubmitting.value = false
  }
}

const onCancel = () => {
  const { goBack } = useSmartBack(`/groups/${groupId}/settle`)
  goBack()
}

useHead({
  title,
})
</script>
