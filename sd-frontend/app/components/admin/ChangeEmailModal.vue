<script setup lang="ts">
const props = defineProps<{
  open?: boolean
  userId: string
  currentEmail: string
  pendingEmail?: string | null
}>()

const emit = defineEmits<{
  'update:open': [value: boolean]
  'success': []
}>()

const isOpen = computed({
  get: () => props.open,
  set: value => emit('update:open', value),
})

const { requestEmailChange } = useUsers()

const isSubmitting = ref(false)
const newEmailField = useTemplateRef<{ inputRef: HTMLInputElement | null }>('newEmailField')

const emailForm = ref({
  newEmail: '',
  currentPassword: '',
})

// No dedicated locale key for a "must differ" message, so the rule is
// enforced as a validity gate (submit stays disabled) instead of an
// inline error string
const isSameEmail = computed(() => {
  return emailForm.value.newEmail.trim().toLowerCase() === props.currentEmail.trim().toLowerCase()
})

const isEmailFormValid = computed(() => {
  return Boolean(
    emailForm.value.newEmail.trim()
    && emailForm.value.currentPassword
    && !isSameEmail.value,
  )
})

const resetForm = () => {
  emailForm.value = {
    newEmail: '',
    currentPassword: '',
  }
}

const closeEmailModal = () => {
  if (!isSubmitting.value) {
    resetForm()
    isOpen.value = false
  }
}

const handleEmailChange = async () => {
  if (!isEmailFormValid.value || isSubmitting.value) return

  isSubmitting.value = true
  let hasFailed = false

  try {
    await requestEmailChange(props.userId, {
      newEmail: emailForm.value.newEmail.trim(),
      currentPassword: emailForm.value.currentPassword,
    })

    // The composable already toasted the success message
    resetForm()
    isOpen.value = false
    emit('success')
  }
  catch {
    // The composable already toasted the error; keep the modal open
    // with the entered values so the admin can retry
    hasFailed = true
  }
  finally {
    isSubmitting.value = false
  }

  // Sending disabled the control in use, which drops its focus. The fields accept
  // focus again only once they are re-enabled in the page.
  if (hasFailed) {
    await nextTick()
    newEmailField.value?.inputRef?.focus()
  }
}
</script>

<template>
  <UModal
    v-model:open="isOpen"
    :close="false"
    :dismissible="!isSubmitting"
    :title="$t('admin.changeEmailTitle')"
    :description="$t('admin.changeEmailDescription')"
    @update:open="(value) => { if (!value) closeEmailModal() }"
  >
    <template #body>
      <div class="space-y-4 w-full">
        <div>
          <p class="text-sm text-toned">
            {{ $t('admin.email') }}
          </p>
          <p class="font-medium text-highlighted wrap-anywhere">
            {{ currentEmail }}
          </p>
          <p
            v-if="pendingEmail"
            class="mt-1 text-sm text-warning wrap-anywhere"
          >
            {{ $t('admin.pendingEmail', { email: pendingEmail }) }}
          </p>
        </div>

        <UForm
          :state="emailForm"
          class="space-y-4 w-full"
          @submit.prevent="handleEmailChange"
        >
          <UFormField
            :label="$t('admin.newEmail')"
            name="newEmail"
            required
          >
            <UInput
              ref="newEmailField"
              v-model="emailForm.newEmail"
              type="email"
              :placeholder="$t('admin.enterEmail')"
              autocomplete="email"
              required
              class="w-full"
              :disabled="isSubmitting"
            />
          </UFormField>

          <UFormField
            :label="$t('admin.currentPassword')"
            name="currentPassword"
            required
          >
            <UInput
              v-model="emailForm.currentPassword"
              type="password"
              autocomplete="current-password"
              required
              class="w-full"
              :disabled="isSubmitting"
            />
          </UFormField>
        </UForm>
      </div>

      <!-- Not in the footer slot: with enlarged text a fixed footer would leave no room
           for the fields on a phone -->
      <div class="mt-6 flex flex-wrap justify-end gap-3">
        <UButton
          color="neutral"
          variant="ghost"
          :disabled="isSubmitting"
          @click="closeEmailModal"
        >
          {{ $t('admin.cancel') }}
        </UButton>
        <UButton
          :loading="isSubmitting"
          :disabled="isSubmitting || !isEmailFormValid"
          @click="handleEmailChange"
        >
          {{ $t('admin.sendVerification') }}
        </UButton>
      </div>
    </template>
  </UModal>
</template>
