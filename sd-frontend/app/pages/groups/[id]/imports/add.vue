<template>
  <UiLoadingSpinner
    v-if="isPageLoading"
    :text="$t('groups.loadingGroupDetails')"
  />
  <GroupsReadOnlyGate
    v-else
    :group-id="groupId"
  >
    <div class="mx-auto w-full max-w-3xl py-6 sm:py-8">
      <!-- The header's own arrow always leaves the page; this one goes back one step -->
      <div class="mb-6 flex items-start gap-2">
        <UButton
          v-if="currentStep !== 'importing'"
          icon="i-lucide-arrow-left"
          color="neutral"
          variant="ghost"
          square
          class="-ms-2.5"
          :aria-label="$t('common.back')"
          @click="currentStep === 'upload' ? leaveImport() : onBack()"
        />
        <UiCardHeader
          :title="$t('imports.addImportTitle')"
          :subtitle="group ? $t('imports.importExpensesFrom', { name: group.name }) : null"
          size="lg"
          class="min-w-0"
        />
      </div>

      <UiEmptyState
        v-if="loadFailed"
        icon="i-lucide-circle-alert"
        :title="$t('groups.unableToLoad')"
      >
        <template #action>
          <UButton
            color="neutral"
            variant="soft"
            :label="$t('common.retry')"
            @click="retryLoad"
          />
        </template>
      </UiEmptyState>

      <template v-else>
        <ol class="mb-4 flex flex-wrap items-center gap-x-2 gap-y-2">
          <li
            v-for="step in steps"
            :key="step.id"
            :aria-current="step.active ? 'step' : undefined"
            class="flex items-center gap-1.5 rounded-full px-3 py-1.5 text-sm font-medium"
            :class="step.active ? 'bg-inverted text-inverted' : 'bg-elevated text-toned'"
          >
            {{ step.label }}
            <template v-if="step.done">
              <UIcon
                name="i-lucide-check"
                class="size-4 shrink-0"
              />
              <span class="sr-only">{{ $t('imports.completed') }}</span>
            </template>
          </li>
        </ol>

        <!-- The panel changes without a page load, which a screen reader would not notice -->
        <p
          class="sr-only"
          role="status"
        >
          {{ currentStep === 'upload' ? '' : getPageTitle() }}
        </p>

        <ImportAnalysisResults
          v-if="currentStep === 'analysis'"
          :analysis-results="analysisResultsForTemplate"
        />

        <ImportMappingForm
          v-else-if="currentStep === 'configure'"
          :analysis-results="analysisResultsForTemplate"
          :group-id="groupId"
          :is-importing="isImporting"
          @submit="onMappingSubmit"
        >
          <template #actions>
            <UButton
              :label="$t('imports.back')"
              color="neutral"
              variant="ghost"
              size="lg"
              icon="i-lucide-arrow-left"
              class="justify-center sm:-ms-2"
              @click="onBack"
            />
            <UButton
              :label="$t('imports.cancel')"
              color="neutral"
              variant="ghost"
              size="lg"
              class="justify-center sm:ms-auto"
              :disabled="isImporting"
              @click="onCancel"
            />
          </template>
        </ImportMappingForm>

        <UCard v-else-if="currentStep === 'importing'">
          <div class="py-8 text-center">
            <UIcon
              name="i-lucide-loader-2"
              class="mx-auto size-10 animate-spin text-muted"
            />
            <h2 class="mt-4 font-display text-xl font-semibold text-highlighted text-balance">
              {{ $t('imports.importInProgress') }}
            </h2>
            <p class="mt-1 text-sm text-toned text-balance">
              {{ $t('imports.importInProgressDescription') }}
            </p>
          </div>
        </UCard>

        <UCard v-else>
          <div class="space-y-5">
            <UFormField
              v-if="!isAliasMode"
              :label="$t('imports.importType')"
            >
              <USelect
                v-model="selectedImportType"
                :items="importTypeOptions"
                :placeholder="$t('imports.selectImportType')"
                class="w-full"
              />
            </UFormField>
            <!-- A group with subgroups accepts one format, so there is nothing to choose -->
            <div v-else>
              <p class="text-sm text-toned">
                {{ $t('imports.importType') }}
              </p>
              <p class="font-medium text-highlighted">
                {{ getImportTypeLabel() }}
              </p>
            </div>

            <UFileUpload
              v-model="selectedFile"
              :accept="acceptedFileTypes"
              :multiple="false"
              :label="$t('imports.dragDrop')"
              :description="fileFormatDescription"
              layout="list"
              :ui="{
                base: 'min-h-40 rounded-2xl border-field bg-well p-3',
                wrapper: 'px-0',
                label: 'text-highlighted',
                description: 'max-w-full wrap-break-word text-balance',
                file: 'rounded-2xl border-0 bg-raised py-2.5 ps-4 text-sm',
                fileName: 'whitespace-normal wrap-anywhere',
              }"
            />

            <UAlert
              v-if="analysisError"
              role="alert"
              color="error"
              variant="soft"
              icon="i-lucide-circle-alert"
              :title="$t('imports.analysisFailed.title')"
              :description="analysisError"
            />
          </div>
        </UCard>

        <!-- Reversed on phones, so the main button comes first. The mapping form holds its own row,
             because its main button submits the form. -->
        <div
          v-if="currentStep !== 'configure'"
          class="mt-4 flex flex-col-reverse gap-2 sm:flex-row sm:items-center sm:gap-3"
        >
          <UButton
            v-if="currentStep === 'analysis'"
            :label="$t('imports.back')"
            :color="hasNoData ? 'primary' : 'neutral'"
            :variant="hasNoData ? 'solid' : 'ghost'"
            size="lg"
            icon="i-lucide-arrow-left"
            class="justify-center"
            :class="hasNoData ? 'max-sm:order-last' : 'sm:-ms-2'"
            @click="onBack"
          />
          <UButton
            :label="$t('imports.cancel')"
            color="neutral"
            variant="ghost"
            size="lg"
            class="justify-center sm:ms-auto"
            :disabled="isAnalyzing || isImporting"
            @click="onCancel"
          />
          <UButton
            v-if="currentStep === 'upload'"
            :label="$t('imports.analyzeFile')"
            size="lg"
            class="justify-center"
            :loading="isAnalyzing"
            :disabled="!canAnalyze"
            @click="onAnalyze"
          />
          <UButton
            v-else-if="currentStep === 'analysis'"
            :label="$t('imports.next')"
            :color="hasNoData ? 'neutral' : 'primary'"
            :variant="hasNoData ? 'soft' : 'solid'"
            size="lg"
            trailing-icon="i-lucide-arrow-right"
            class="justify-center"
            @click="currentStep = 'configure'"
          />
        </div>
      </template>
    </div>
  </GroupsReadOnlyGate>
</template>

<script setup lang="ts">
import type { ImportAnalysis, ImportStatus, ImportMapping } from '~/types/domain'

const { t } = useI18n()
const route = useRoute()
const groupId = String(route.params.id)

const { currentGroup, fetchGroup } = useGroups()
const importExport = useImportExport(groupId)
const { analyzeFile, importWithMapping, fetchImports, isAnalyzing, isImporting, clearAnalysis } = importExport
const { showError } = useNotifications()
const { failureMessage } = useFailureMessage()
const { goBack: leaveImport } = useSmartBack(`/groups/${groupId}/imports`)

// Unwrap readonly refs for template binding (readonly arrays can't bind to mutable props)
const analysisResults = computed(() => {
  const val = importExport.analysisResults.value
  if (!val) return null
  return {
    fileHash: val.fileHash,
    members: val.members ? [...val.members] : [],
    categories: val.categories ? [...val.categories] : [],
    paymentModes: val.paymentModes ? [...val.paymentModes] : [],
    aliases: val.aliases ? [...val.aliases] : [],
  } as ImportAnalysis
})
const currentImport = computed(() => importExport.currentImport.value ? { ...importExport.currentImport.value } as ImportStatus : null)

const group = computed(() => currentGroup.value)
const selectedImportType = ref(1)
const selectedFile = ref<File | null>(null)
const analysisError = ref<string | null>(null)
type Step = 'upload' | 'analysis' | 'configure' | 'importing'
const currentStep = ref<Step>('upload')
const isPageLoading = ref(true)
// Which formats a group accepts depends on its data, so the form needs it
const loadFailed = ref(false)

// Template-safe computed (avoids `|` filter syntax in template)
const analysisResultsForTemplate = computed(() => analysisResults.value as ImportAnalysis | null)

// A file without anything to map: choosing another one is the sensible next move
const hasNoData = computed(() => {
  const { aliases = [], members = [], categories = [], paymentModes = [] } = analysisResults.value ?? {}
  return aliases.length + members.length + categories.length + paymentModes.length === 0
})

const isAliasMode = computed(() => !!group.value?.useAliases)

const steps = computed(() => [
  { id: 'upload', label: t('imports.upload'), active: currentStep.value === 'upload', done: currentStep.value !== 'upload' },
  { id: 'configure', label: t('imports.configureStep'), active: currentStep.value === 'configure' || currentStep.value === 'analysis', done: currentStep.value === 'importing' },
  { id: 'importing', label: t('imports.importStep'), active: currentStep.value === 'importing', done: false },
])

const importTypeOptions = [
  { value: 1, label: 'Cospend' },
  { value: 2, label: 'SplitDuo' },
  { value: 3, label: 'Splitwise' },
  { value: 4, label: 'SplitDuo Alias' },
]

const acceptedFileTypes = computed(() => {
  if (selectedImportType.value === 1) return '.csv'
  return '.csv'
})

const fileFormatDescription = computed(() => {
  if (selectedImportType.value === 1) {
    return t('imports.cospendFormat')
  }
  if (selectedImportType.value === 2) {
    return t('imports.splitDuoFormat')
  }
  if (selectedImportType.value === 3) {
    return t('imports.splitwiseFormat')
  }
  if (selectedImportType.value === 4) {
    return t('imports.splitDuoAliasFormat')
  }
  return t('imports.genericFormat')
})

const canAnalyze = computed(() => {
  return selectedFile.value && selectedImportType.value && !isAnalyzing.value
})

const clearFile = () => {
  selectedFile.value = null
}

const validateFile = (file: File) => {
  // Validate file size (10MB limit)
  if (file.size > 10 * 1024 * 1024) {
    showError(t('imports.fileSizeError'))
    clearFile()
    return false
  }

  // Validate file type
  const extension = file.name.split('.').pop()?.toLowerCase()
  const expectedExtension = 'csv' // Both Cospend and SplitDuo use CSV format

  if (extension !== expectedExtension) {
    showError(t('imports.fileTypeError', { type: expectedExtension.toUpperCase(), importType: getImportTypeLabel() }))
    clearFile()
    return false
  }

  return true
}

// Watch for file changes and validate
watch(selectedFile, (newFile) => {
  analysisError.value = null
  if (newFile) {
    validateFile(newFile)
  }
}, { immediate: true })

const describeAnalysisFailure = (error: unknown): string => {
  const { statusCode } = error as Partial<RequestError>
  const checkFile = t('imports.analysisFailed.description')

  // The backend's texts are localized only for an archived group and a file imported before
  if (statusCode === 403 || statusCode === 409) return backendMessage(error) ?? t('failures.unexpected')
  // It answers 500 for a file it cannot read
  if (statusCode === 500 && apiFailure(error) !== 'noConnection') return checkFile
  return failureMessage(error, checkFile)
}

const onAnalyze = async () => {
  if (!canAnalyze.value) return

  if (!selectedFile.value) {
    showError(t('imports.selectFileFirst'))
    return
  }

  try {
    const result = await analyzeFile(selectedFile.value, selectedImportType.value)
    if (result) {
      currentStep.value = 'analysis'
    }
  }
  catch (error: unknown) {
    console.error('Analysis failed:', error)
    analysisError.value = describeAnalysisFailure(error)
    // The button was disabled while the file was sent, which drops its focus
    await restoreLostFocus()
  }
}

const onMappingSubmit = async (mappingConfig: {
  userMappings: Record<string, string | undefined>
  aliasMappings: Record<string, string | undefined>
  categoryMappings: Record<number, number | undefined>
  paymentModeMappings: Record<number, number | undefined>
}) => {
  try {
    currentStep.value = 'importing'
    const result = await importWithMapping(mappingConfig as unknown as ImportMapping)
    if (result) {
      // Navigate back to imports list
      navigateTo(`/groups/${groupId}/imports`)
    }
  }
  catch (error: unknown) {
    console.error('Import failed:', error)
    // Stay on configure step on error
    currentStep.value = 'configure'
  }
}

const onBack = () => {
  if (currentStep.value === 'analysis') {
    currentStep.value = 'upload'
  }
  else if (currentStep.value === 'configure') {
    currentStep.value = 'analysis'
  }
}

const onCancel = () => {
  if (isAnalyzing.value || isImporting.value) return

  clearAnalysis()
  navigateTo(`/groups/${groupId}/imports`)
}

const getPageTitle = () => {
  switch (currentStep.value) {
    case 'upload': return t('imports.addImportTitle')
    case 'analysis': return t('imports.analysisResults')
    case 'configure': return t('imports.configureMappings')
    case 'importing': return t('imports.importInProgress')
    default: return t('imports.addImportTitle')
  }
}

const getImportTypeLabel = () => {
  return importTypeOptions.find(opt => opt.value === selectedImportType.value)?.label || t('imports.unknown')
}

// Watch alias mode and force SplitDuoAlias import type
watch(isAliasMode, (newValue) => {
  if (newValue) {
    selectedImportType.value = 4
  }
})

// Watch import type changes and clear file if format doesn't match
watch(selectedImportType, () => {
  if (selectedFile.value) {
    const extension = selectedFile.value.name.split('.').pop()?.toLowerCase()
    const expectedExtension = 'csv' // All import types use CSV format

    if (extension !== expectedExtension) {
      clearFile()
    }
  }
})

// Clear state when leaving page
onBeforeUnmount(() => {
  clearAnalysis()
})

// The button that changed the step is gone in the next one
watch(currentStep, () => restoreLostFocus())

const loadGroup = async () => {
  try {
    await fetchGroup(groupId)
    loadFailed.value = false
  }
  catch {
    // Error shown via toast
    loadFailed.value = true
  }
  finally {
    isPageLoading.value = false
  }
}

const retryLoad = async () => {
  await loadGroup()
  await restoreLostFocus()
}

onMounted(async () => {
  if (groupId) {
    await loadGroup()
    if (loadFailed.value) return

    if (isAliasMode.value) {
      selectedImportType.value = 4
    }

    // Check if we're continuing an existing import
    const continueImportId = typeof route.query.continue === 'string' ? route.query.continue : undefined
    if (continueImportId) {
      // Load the existing import and set appropriate step
      await loadExistingImport(continueImportId)
    }
  }
})

const loadExistingImport = async (importGuid: string) => {
  try {
    // Fetch the specific import to get its analysis results
    // For now, we'll need to fetch from the imports list
    // In a real implementation, you might have a separate endpoint
    const { imports } = useImportExport(groupId)
    await fetchImports({ page: 1 }) // This should load recent imports

    const existingImport = imports.value.find((imp: ImportStatus) => imp.id === importGuid)
    if (existingImport && existingImport.importStatusId === 5) {
      // Set the current import and analysis results
      // analysisResults is already parsed by fetchImports
      ;(currentImport as { value: ImportStatus | null }).value = existingImport
      ;(analysisResults as { value: ImportAnalysis | null }).value = existingImport.analysisResults as ImportAnalysis | null
      currentStep.value = 'configure' // Skip to configuration step
    }
    else {
      showError(t('imports.importNotReady'))
    }
  }
  catch (error: unknown) {
    console.error('Failed to load existing import:', error)
    showError(t('imports.failedToLoadImport'))
  }
}

useHead({
  title: computed(() => `${t('imports.addImportTitle')} - ${group.value?.name || ''}`),
})

definePageMeta({
  middleware: 'auth',
})
</script>
