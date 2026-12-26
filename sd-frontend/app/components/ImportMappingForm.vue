<template>
  <div>
    <UCard>
      <h2 class="font-display text-xl font-semibold text-highlighted">
        {{ $t('imports.configureMappings') }}
      </h2>
      <p class="mt-1 text-sm text-toned">
        {{ $t('imports.configureHowToMap') }}
      </p>

      <UAlert
        v-if="loadFailed"
        role="alert"
        class="mt-4"
        color="error"
        variant="soft"
        icon="i-lucide-circle-alert"
        :title="$t('groups.unableToLoadMembers')"
        :actions="[{ label: $t('common.retry'), color: 'neutral', variant: 'soft', onClick: retryLoad }]"
      />

      <UForm
        :id="formId"
        ref="form"
        :state="mappingState"
        :validate="validate"
        class="mt-6 space-y-8"
        @submit="onSubmit"
      >
        <section v-if="analysisResults?.members?.length">
          <h3 class="font-medium text-highlighted">
            {{ $t('imports.userMappings') }}
          </h3>
          <p class="mt-0.5 text-sm text-toned">
            {{ $t('imports.userMappingsDescription') }}
          </p>
          <div class="mt-2 divide-y divide-default">
            <UFormField
              v-for="member in analysisResults?.members"
              :key="member.key"
              :name="`userMappings.${member.key}`"
              :label="member.value"
              :ui="MAPPING_ROW"
            >
              <USelect
                v-model="mappingState.userMappings[member.key]"
                :items="groupMemberOptions"
                :placeholder="$t('imports.selectGroupMember')"
                :loading="loadingGroupData"
                :ui="WRAPPING_SELECT"
                class="w-full"
              >
                <!-- The value slot, because the leading slot only leaves room for one icon -->
                <template
                  v-if="memberFor(member.key)"
                  #default
                >
                  <!-- The basis is in rem, so enlarged text drops below the avatar and gets the full width -->
                  <span class="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1">
                    <UserAvatar
                      :user="memberFor(member.key)!.user"
                      :person-slot="personSlot(memberFor(member.key)!.user.id)"
                      size="xs"
                      class="shrink-0"
                      aria-hidden="true"
                    />
                    <span class="min-w-0 flex-[1_1_7rem] text-start whitespace-normal wrap-anywhere">{{ memberFor(member.key)!.label }}</span>
                  </span>
                </template>
              </USelect>
            </UFormField>
          </div>
        </section>

        <section v-if="analysisResults?.aliases?.length">
          <h3 class="font-medium text-highlighted">
            {{ $t('imports.aliasMappings') }}
          </h3>
          <p class="mt-0.5 text-sm text-toned">
            {{ $t('imports.aliasMappingsDescription') }}
          </p>
          <div class="mt-2 divide-y divide-default">
            <UFormField
              v-for="alias in analysisResults?.aliases"
              :key="alias.key"
              :name="`aliasMappings.${alias.key}`"
              :label="alias.value"
              :ui="MAPPING_ROW"
            >
              <USelect
                v-model="mappingState.aliasMappings[alias.key]"
                :items="aliasOptions"
                :placeholder="$t('imports.selectGroupAlias')"
                :loading="loadingGroupData"
                :ui="WRAPPING_SELECT"
                class="w-full"
              />
            </UFormField>
          </div>
        </section>

        <section v-if="analysisResults?.categories?.length">
          <h3 class="font-medium text-highlighted">
            {{ $t('imports.categoryMappings') }}
          </h3>
          <p class="mt-0.5 text-sm text-toned">
            {{ $t('imports.categoryMappingsDescription') }}
          </p>
          <div class="mt-2 divide-y divide-default">
            <UFormField
              v-for="category in analysisResults?.categories"
              :key="category.key"
              :name="`categoryMappings.${category.key}`"
              :label="category.value || $t('imports.category', { key: category.key })"
              :ui="MAPPING_ROW"
            >
              <USelect
                v-model="mappingState.categoryMappings[parseInt(category.key)]"
                :items="[...categories]"
                value-key="id"
                label-key="name"
                :placeholder="$t('imports.selectCategory')"
                :loading="loadingGroupData"
                :ui="WRAPPING_SELECT"
                class="w-full"
              />
            </UFormField>
          </div>
        </section>

        <section v-if="analysisResults?.paymentModes?.length">
          <h3 class="font-medium text-highlighted">
            {{ $t('imports.paymentModeMappings') }}
          </h3>
          <p class="mt-0.5 text-sm text-toned">
            {{ $t('imports.paymentModeMappingsDescription') }}
          </p>
          <div class="mt-2 divide-y divide-default">
            <UFormField
              v-for="paymentMode in analysisResults?.paymentModes"
              :key="paymentMode.key"
              :name="`paymentModeMappings.${paymentMode.key}`"
              :label="paymentMode.value || $t('imports.mode', { key: paymentMode.key })"
              :ui="MAPPING_ROW"
            >
              <USelect
                v-model="mappingState.paymentModeMappings[parseInt(paymentMode.key)]"
                :items="[...paymentModes]"
                value-key="id"
                label-key="name"
                :placeholder="$t('imports.selectPaymentMode')"
                :loading="loadingGroupData"
                :ui="WRAPPING_SELECT"
                class="w-full"
              />
            </UFormField>
          </div>
        </section>

        <!-- Neutral, because it shows from the start: nobody has made a mistake yet -->
        <UAlert
          v-if="hasValidationErrors"
          color="neutral"
          variant="soft"
          icon="i-lucide-info"
          :title="$t('imports.missingRequiredMappings')"
          :description="$t('imports.configureAllMappings')"
        />
      </UForm>
    </UCard>

    <!-- Outside the panel, where the other import steps have their buttons -->
    <div class="mt-4 flex flex-col-reverse gap-2 sm:flex-row sm:items-center sm:gap-3">
      <slot name="actions" />
      <UButton
        type="submit"
        :form="formId"
        size="lg"
        class="justify-center"
        :loading="isImporting"
        :disabled="hasValidationErrors || isImporting"
      >
        {{ $t('imports.startImport') }}
      </UButton>
    </div>
  </div>
</template>

<script setup lang="ts">
import type { ImportAnalysis, GroupMember } from '~/types/domain'

const { t } = useI18n()
const props = defineProps<{
  analysisResults: ImportAnalysis | null
  groupId: string
  isImporting?: boolean
}>()

const emit = defineEmits<{
  submit: [payload: {
    userMappings: Record<string, string | undefined>
    aliasMappings: Record<string, string | undefined>
    categoryMappings: Record<number, number | undefined>
    paymentModeMappings: Record<number, number | undefined>
  }]
}>()

// Composables
const { fetchGroupMembers } = useGroups()
const { fetchAliases } = useAliases()
const { categories } = useCategories()
const { paymentModes } = usePaymentModes()
const { showError } = useNotifications()
const { registerPeople, personSlot } = useGroupPeople(() => props.groupId)

// One source name per row, beside its field from sm up. Everything wraps: names in a file can be long
const MAPPING_ROW = {
  root: 'grid gap-x-6 gap-y-1.5 py-3 sm:grid-cols-2 sm:items-center',
  wrapper: 'min-w-0',
  label: 'font-normal wrap-anywhere',
  container: 'min-w-0',
}

const WRAPPING_SELECT = {
  value: 'overflow-visible text-start whitespace-normal',
  placeholder: 'overflow-visible text-start whitespace-normal',
}

// State
const form = ref<unknown>(null)
// Ties the submit button to the form it stands outside of
const formId = useId()
const loadingGroupData = ref(false)
// Without the group's people the menus are empty, which would look like an empty group
const loadFailed = ref(false)
const groupMemberOptions = ref<Array<{ value: string, label: string, user: GroupMember['user'] & { id: string } }>>([])
const aliasOptions = ref<Array<{ value: string, label: string }>>([])

interface MappingState {
  userMappings: Record<string, string | undefined>
  aliasMappings: Record<string, string | undefined>
  categoryMappings: Record<number, number | undefined>
  paymentModeMappings: Record<number, number | undefined>
}

// Initialize mapping state
const mappingState = reactive<MappingState>({
  userMappings: {},
  aliasMappings: {},
  categoryMappings: {},
  paymentModeMappings: {},
})

// Initialize mapping objects based on analysis results
const initializeMappings = () => {
  const results = props.analysisResults
  if (!results) return

  // Initialize user mappings
  results.members?.forEach((member) => {
    mappingState.userMappings[member.key] = undefined
  })

  // Initialize alias mappings
  results.aliases?.forEach((alias) => {
    mappingState.aliasMappings[alias.key] = undefined
  })

  // Initialize category mappings (convert keys to numbers)
  results.categories?.forEach((category) => {
    mappingState.categoryMappings[parseInt(category.key)] = undefined
  })

  // Initialize payment mode mappings (convert keys to numbers)
  results.paymentModes?.forEach((paymentMode) => {
    mappingState.paymentModeMappings[parseInt(paymentMode.key)] = undefined
  })
}

// Form validation
interface ValidationError {
  name: string
  message: string
}

const validate = (): ValidationError[] => {
  const errors: ValidationError[] = []
  const results = props.analysisResults
  if (!results) return errors

  // User mapping validation - all required
  results.members?.forEach((member) => {
    if (!mappingState.userMappings[member.key]) {
      errors.push({ name: `userMappings.${member.key}`, message: t('imports.userMappings') + ' ' + t('common.required') })
    }
  })

  // Alias mapping validation - all required
  results.aliases?.forEach((alias) => {
    if (!mappingState.aliasMappings[alias.key]) {
      errors.push({ name: `aliasMappings.${alias.key}`, message: t('imports.aliasMappings') + ' ' + t('common.required') })
    }
  })

  // Category mapping validation - all required
  results.categories?.forEach((category) => {
    if (!mappingState.categoryMappings[parseInt(category.key)]) {
      errors.push({ name: `categoryMappings.${category.key}`, message: t('imports.categoryMappings') + ' ' + t('common.required') })
    }
  })

  // Payment mode mapping validation - all required
  results.paymentModes?.forEach((paymentMode) => {
    if (!mappingState.paymentModeMappings[parseInt(paymentMode.key)]) {
      errors.push({ name: `paymentModeMappings.${paymentMode.key}`, message: t('imports.paymentModeMappings') + ' ' + t('common.required') })
    }
  })

  return errors
}

// Check if there are validation errors
const hasValidationErrors = computed(() => {
  const results = props.analysisResults
  if (!results) return true

  // Check user mappings
  const missingUserMappings = results.members?.some(member =>
    !mappingState.userMappings[member.key],
  )

  // Check alias mappings
  const missingAliasMappings = results.aliases?.some(alias =>
    !mappingState.aliasMappings[alias.key],
  )

  // Check category mappings
  const missingCategoryMappings = results.categories?.some(category =>
    !mappingState.categoryMappings[parseInt(category.key)],
  )

  // Check payment mode mappings
  const missingPaymentModeMappings = results.paymentModes?.some(paymentMode =>
    !mappingState.paymentModeMappings[parseInt(paymentMode.key)],
  )

  return missingUserMappings || missingAliasMappings || missingCategoryMappings || missingPaymentModeMappings
})

// Load group data for mapping options
const loadGroupData = async () => {
  if (!props.groupId) return

  loadingGroupData.value = true
  loadFailed.value = false
  try {
    let gm: GroupMember[] | undefined
    if (props.groupId) {
      gm = await fetchGroupMembers(props.groupId)
    }

    if (gm && gm.length > 0) {
      groupMemberOptions.value = gm.map(member => ({
        value: member.user.id ?? '',
        label: `${member.user.firstName} (${member.user.email || t('imports.noEmail')})`,
        user: { ...member.user, id: member.user.id ?? '' },
      }))
      registerPeople(gm.map(member => member.user.id ?? ''))
    }
    else {
      groupMemberOptions.value = []
    }

    const aliases = await fetchAliases(props.groupId)
    if (aliases && aliases.length > 0) {
      aliasOptions.value = aliases.map(alias => ({
        value: alias.id,
        label: alias.name,
      }))
    }
    else {
      aliasOptions.value = []
    }
  }
  catch (error: unknown) {
    loadFailed.value = true
    console.error('Failed to load group data:', error)
    showError(t('imports.failedToLoadImport'))
  }
  finally {
    loadingGroupData.value = false
  }
}

const retryLoad = async () => {
  await loadGroupData()
  await restoreLostFocus()
}

// The group member chosen for a name in the file
const memberFor = (sourceKey: string) =>
  groupMemberOptions.value.find(option => option.value === mappingState.userMappings[sourceKey])

const onSubmit = () => {
  if (hasValidationErrors.value) return

  emit('submit', {
    userMappings: mappingState.userMappings,
    aliasMappings: mappingState.aliasMappings,
    categoryMappings: mappingState.categoryMappings,
    paymentModeMappings: mappingState.paymentModeMappings,
  })
}

// Initialize on mount
onMounted(async () => {
  initializeMappings()
  await loadGroupData()
})

// Watch for analysis results changes
watch(() => props.analysisResults, () => {
  initializeMappings()
}, { immediate: true })
</script>
