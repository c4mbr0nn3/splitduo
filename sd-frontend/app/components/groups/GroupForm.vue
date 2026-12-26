<template>
  <div class="mx-auto w-full max-w-2xl py-6 sm:py-8">
    <UiCardHeader
      size="lg"
      :title="title"
      :subtitle="subtitle"
      :back-to="backTo"
      class="mb-6"
    />
    <UCard>
      <UForm
        :state="form"
        class="space-y-5"
        @submit="onSubmit"
      >
        <UFormField
          :label="$t('groups.groupName')"
          name="name"
          required
        >
          <UInput
            v-model="form.name"
            :placeholder="$t('groups.enterGroupName')"
            required
            class="w-full"
          />
        </UFormField>
        <UFormField
          :label="$t('groups.description')"
          name="description"
        >
          <UInput
            v-model="form.description"
            :placeholder="$t('groups.enterDescription')"
            class="w-full"
          />
        </UFormField>
        <UFormField name="useAliases">
          <!-- When disabled only the control fades: the text explains why, so it stays readable -->
          <USwitch
            v-model="form.useAliases"
            :label="$t('groups.useAliases')"
            :description="disabledAliases ? $t('groups.aliasCannotChange') : $t('groups.useAliasesDescription')"
            :disabled="disabledAliases"
            :ui="disabledAliases ? { root: 'opacity-100', base: 'opacity-75' } : undefined"
          />
        </UFormField>
        <div class="flex flex-col-reverse gap-3 pt-1 sm:flex-row sm:justify-end">
          <UButton
            :label="$t('common.cancel')"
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
  </div>
</template>

<script setup lang="ts">
interface GroupFormData {
  name: string
  description: string
  useAliases: boolean
}

interface Props {
  title: string
  subtitle?: string
  /** Where the header's back button leads when there is no history to go back to */
  backTo: string
  submitLabel: string
  initialData?: GroupFormData
  loading?: boolean
  disabledAliases?: boolean
}
const props = withDefaults(defineProps<Props>(), {
  subtitle: undefined,
  initialData: () => ({ name: '', description: '', useAliases: false }),
  loading: false,
  disabledAliases: false,
})

const emit = defineEmits<{
  submit: [data: GroupFormData]
  cancel: []
}>()

const form = ref<GroupFormData>({
  name: '',
  description: '',
  useAliases: false,
})

// Immediate: a page that shows a spinner while loading mounts this form with the data already there
watch(() => props.initialData, (newData) => {
  form.value = {
    name: newData?.name ?? '',
    description: newData?.description ?? '',
    useAliases: newData?.useAliases ?? false,
  }
}, { deep: true, immediate: true })

function onSubmit() {
  emit('submit', { ...form.value })
}
</script>
