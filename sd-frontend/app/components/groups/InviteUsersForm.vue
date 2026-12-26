<template>
  <UFormField
    :label="$t('groups.emailAddress')"
    :help="isValidEmail ? undefined : $t('auth.validEmailRequired')"
  >
    <div class="flex flex-col gap-3 sm:flex-row sm:gap-2">
      <UInput
        v-model="email"
        type="email"
        :placeholder="$t('groups.emailPlaceholder')"
        class="w-full"
        @keydown.enter.prevent="onInvite"
      />
      <!-- The faded main button still reads as active on a light panel, so disabled is a grey one -->
      <UButton
        icon="i-lucide-send"
        size="lg"
        class="shrink-0 justify-center disabled:bg-accented disabled:text-muted disabled:opacity-100 sm:py-2"
        :label="$t('groups.invite')"
        :loading="isLoading"
        :disabled="!isValidEmail"
        @click="onInvite"
      />
    </div>
  </UFormField>
</template>

<script setup lang="ts">
import type { SendInvitationResponse } from '~/types/domain'

interface Props {
  groupId: string
}
const props = defineProps<Props>()

const emit = defineEmits<{
  success: [result: SendInvitationResponse | undefined]
}>()

const { sendInvitation, isLoading } = useInvitations()

const email = ref('')

const isValidEmail = computed(() => {
  return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.value)
})

const onInvite = async () => {
  if (!isValidEmail.value) return

  try {
    const result = await sendInvitation(props.groupId, email.value)
    email.value = ''
    emit('success', result)
  }
  catch {
    // Error already shown via toast in composable
  }
}
</script>
