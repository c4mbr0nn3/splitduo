<template>
  <UCard>
    <div class="flex flex-wrap items-start justify-between gap-x-4 gap-y-3">
      <div class="min-w-0 flex-[1_1_9rem]">
        <h2 class="font-display text-xl font-semibold text-highlighted">
          {{ $t('push.settings.title') }}
        </h2>
        <p class="mt-1 text-sm text-toned">
          {{ $t('push.settings.description') }}
        </p>
      </div>
      <USwitch
        size="xl"
        class="shrink-0"
        :model-value="pushEnabled"
        :disabled="!canToggle"
        :loading="isLoading"
        :aria-label="$t('push.settings.title')"
        @update:model-value="onToggle"
      />
    </div>

    <p
      v-if="blocker"
      class="mt-4 flex items-start gap-2.5 text-sm text-highlighted"
    >
      <UIcon
        name="i-lucide-bell-off"
        class="mt-0.5 size-4 shrink-0 text-muted"
      />
      <span class="min-w-0">{{ blocker }}</span>
    </p>

    <p
      v-if="showIosHint"
      class="mt-4 flex items-start gap-2.5 text-sm text-highlighted"
    >
      <UIcon
        name="i-lucide-smartphone"
        class="mt-0.5 size-4 shrink-0 text-muted"
      />
      <span class="min-w-0">{{ $t('push.settings.iosHint') }}</span>
    </p>

    <div
      v-if="pushEnabled"
      class="mt-5 border-t border-default pt-4"
    >
      <h3 class="font-medium text-highlighted">
        {{ $t('push.settings.devicesTitle') }}
      </h3>
      <USkeleton
        v-if="isLoadingDevices"
        class="mt-3 h-12 w-full"
      />
      <ul
        v-else-if="devices.length"
        class="mt-1 divide-y divide-default"
      >
        <li
          v-for="device in devices"
          :key="device.id"
          class="flex min-h-16 flex-wrap items-center justify-between gap-x-3 gap-y-1 py-3 last:pb-0"
        >
          <div class="min-w-0 flex-[1_1_10rem]">
            <div class="flex flex-wrap items-center gap-x-2 gap-y-1">
              <p class="min-w-0 text-sm font-medium text-highlighted wrap-anywhere">
                {{ device.deviceName }}
              </p>
              <UBadge
                v-if="device.isCurrent"
                color="neutral"
                variant="soft"
                size="sm"
                :label="$t('push.settings.thisDevice')"
              />
            </div>
            <p class="mt-0.5 text-xs text-muted">
              {{ $t('push.settings.registeredOn', { date: device.registeredOn }) }}
            </p>
          </div>
          <UButton
            :label="$t('push.settings.remove')"
            :aria-label="`${$t('push.settings.remove')}: ${device.deviceName}, ${device.registeredOn}`"
            color="error"
            variant="ghost"
            class="-me-4"
            :loading="removingEndpoint === device.endpoint"
            :disabled="removingEndpoint !== null"
            @click="removeDevice(device.endpoint)"
          />
        </li>
      </ul>
      <p
        v-else
        class="mt-2 text-sm text-toned"
      >
        {{ $t('push.settings.noDevices') }}
      </p>
    </div>
  </UCard>
</template>

<script setup lang="ts">
import type { PushSubscriptionListItem } from '~/composables/push/usePush'

interface DeviceRow {
  id: string
  endpoint: string
  deviceName: string
  registeredOn: string
  isCurrent: boolean
}

const BROWSERS = [
  { pattern: /Edg(?:e|A|iOS)?\//, name: 'Edge' },
  { pattern: /OPR\/|Opera/, name: 'Opera' },
  { pattern: /SamsungBrowser\//, name: 'Samsung Internet' },
  { pattern: /Firefox\//, name: 'Firefox' },
  { pattern: /Chrome\//, name: 'Chrome' },
  { pattern: /Version\/.*Safari\//, name: 'Safari' },
] as const

const OSES = [
  { pattern: /Windows NT/, name: 'Windows' },
  { pattern: /iPhone|iPad|iPod/, name: 'iOS' },
  { pattern: /Android/, name: 'Android' },
  { pattern: /Macintosh|Mac OS X/, name: 'macOS' },
  { pattern: /Linux/, name: 'Linux' },
] as const

const { t } = useI18n()
const {
  isSupported,
  permission,
  isConfigured,
  isSubscribed,
  subscribe,
  unsubscribe,
  checkConfiguration,
  fetchSubscriptions,
  removeSubscription,
} = usePush()

const isLoading = ref(false)
const isLoadingDevices = ref(false)
const removingEndpoint = ref<string | null>(null)
const devices = ref<DeviceRow[]>([])
const currentUa = navigator.userAgent

const pushEnabled = computed(() =>
  isSupported.value && permission.value === 'granted' && isSubscribed.value,
)

const canToggle = computed(() =>
  isSupported.value && isConfigured.value !== false,
)

// Why notifications are off when the switch alone cannot turn them on
const blocker = computed(() => {
  if (!isSupported.value) return t('push.settings.unsupported')
  if (isConfigured.value === false) return t('push.settings.notConfigured')
  if (permission.value === 'denied') return t('push.settings.blocked')
  return null
})

const showIosHint = computed(() => {
  if (!canToggle.value || pushEnabled.value) return false
  if (!('matchMedia' in window)) return false
  const isAppleMobile = /iPad|iPhone|iPod/.test(currentUa)
    || (currentUa.includes('Macintosh') && 'ontouchend' in document)
  if (!isAppleMobile) return false
  return !window.matchMedia('(display-mode: standalone)').matches
})

const parseDeviceName = (userAgent: string | null): string => {
  if (!userAgent) return t('push.settings.unknownDevice')
  const browser = BROWSERS.find(({ pattern }) => pattern.test(userAgent))?.name
  const os = OSES.find(({ pattern }) => pattern.test(userAgent))?.name
  if (browser && os) return `${browser} ${t('push.settings.on')} ${os}`
  return browser ?? os ?? t('push.settings.unknownDevice')
}

// createdAt/lastUsedAt are unix seconds (backend `long`)
const formatTimestamp = (value: number | null): string => {
  if (!value) return t('push.settings.unknownDevice')
  return formatDateString(new Date(value * 1000))
}

const toDeviceRow = (item: PushSubscriptionListItem): DeviceRow => ({
  id: item.id,
  endpoint: item.endpoint,
  deviceName: parseDeviceName(item.userAgent),
  registeredOn: formatTimestamp(item.createdAt),
  isCurrent: item.userAgent !== null && item.userAgent === currentUa,
})

const loadDevices = async (): Promise<void> => {
  isLoadingDevices.value = true
  devices.value = (await fetchSubscriptions()).map(toDeviceRow)
  isLoadingDevices.value = false
}

const onToggle = async (value: boolean): Promise<void> => {
  isLoading.value = true
  try {
    const ok = value ? await subscribe() : await unsubscribe()
    if (!ok) await checkConfiguration()
  }
  finally {
    isLoading.value = false
  }
}

const removeDevice = async (endpoint: string): Promise<void> => {
  removingEndpoint.value = endpoint
  const removed = await removeSubscription(endpoint)
  if (removed) {
    devices.value = devices.value.filter(device => device.endpoint !== endpoint)
  }
  removingEndpoint.value = null
  await restoreLostFocus()
}

onMounted(() => {
  if (pushEnabled.value) void loadDevices()
})

watch(pushEnabled, (enabled) => {
  if (enabled) void loadDevices()
  else devices.value = []
})
</script>
