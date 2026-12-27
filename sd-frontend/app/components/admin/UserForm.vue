<template>
  <UCard>
    <UForm
      :state="form"
      @submit="onSubmit"
    >
      <div class="grid grid-cols-1 gap-5 sm:grid-cols-2">
        <UFormField
          :label="$t('admin.firstName')"
          name="firstName"
          required
        >
          <UInput
            v-model="form.firstName"
            :placeholder="$t('admin.enterFirstName')"
            required
            class="w-full"
          />
        </UFormField>
        <UFormField
          :label="$t('admin.lastName')"
          name="lastName"
        >
          <UInput
            v-model="form.lastName"
            :placeholder="$t('admin.enterLastName')"
            class="w-full"
          />
        </UFormField>
        <UFormField
          :label="$t('admin.role')"
          name="globalRoleId"
          required
        >
          <USelect
            v-model="form.globalRoleId"
            :items="roleOptions"
            :placeholder="$t('admin.selectRole')"
            :ui="WRAPPING_SELECT"
            class="w-full"
          />
        </UFormField>
      </div>
      <div class="mt-6 flex flex-col-reverse gap-2 sm:flex-row sm:justify-end sm:gap-3">
        <UButton
          :label="$t('admin.cancel')"
          variant="ghost"
          color="neutral"
          size="lg"
          class="justify-center"
          @click="emit('cancel')"
        />
        <UButton
          type="submit"
          size="lg"
          class="justify-center"
          :label="submitLabel"
          :loading="loading"
        />
      </div>
    </UForm>
  </UCard>
</template>

<script setup lang="ts">
// Email is managed separately via the verified email-change flow, so the
// form owns first name, last name, and role only
interface UserFormData {
  firstName: string
  lastName: string
  globalRoleId: number
}

interface Props {
  submitLabel: string
  initialData?: UserFormData
  loading?: boolean
}
const props = withDefaults(defineProps<Props>(), {
  initialData: () => ({
    firstName: '',
    lastName: '',
    globalRoleId: UserRole.BASE_USER,
  }),
  loading: false,
})

const emit = defineEmits<{
  submit: [data: UserFormData]
  cancel: []
}>()

// So enlarged text is not cut off on a phone
const WRAPPING_SELECT = { value: 'overflow-visible text-start whitespace-normal' }

const { t } = useI18n()

const roleOptions = computed(() =>
  UserRole.getSelectOptions().map(({ value, label }) => ({ value, label: t(label) })))

const form = ref({ ...props.initialData })

watch(() => props.initialData, (newData) => {
  form.value = { ...newData }
}, { deep: true })

function onSubmit() {
  emit('submit', { ...form.value })
}
</script>
