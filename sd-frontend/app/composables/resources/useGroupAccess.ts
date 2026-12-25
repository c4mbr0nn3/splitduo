import type { MaybeRefOrGetter } from 'vue'
import type { Group } from '~/types/domain'

// Every useGroups() call owns its own refs, so the status lives in shared state:
// archiving on the detail page then reaches the tabs without a reload.
const useGroupStatuses = () => useState<Record<string, Group['status']>>('group-statuses', () => ({}))

export const useRememberGroupStatus = () => {
  const statuses = useGroupStatuses()
  return (group: Group) => {
    statuses.value = { ...statuses.value, [group.id]: group.status }
  }
}

/**
 * What the UI may offer for a group. Both flags are false until the group has
 * been loaded: `canWrite` keeps write controls from flashing on an archived
 * group, `isReadOnly` keeps the archived notice from flashing on an active one.
 */
export default function useGroupAccess(groupId: MaybeRefOrGetter<string | null | undefined>) {
  const statuses = useGroupStatuses()
  const status = computed(() => statuses.value[toValue(groupId) ?? ''])

  return {
    canWrite: computed(() => status.value === 'active'),
    isReadOnly: computed(() => status.value === 'archived'),
  }
}
