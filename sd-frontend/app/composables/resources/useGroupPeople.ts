import type { MaybeRefOrGetter } from 'vue'
import { assignPersonSlots } from '~/utils/personColor'

/**
 * One stable color per person in a group.
 *
 * Call `registerPeople` with the complete member list wherever a page already
 * loads one (members, balances, alias members); partial lists would give
 * different colors on different screens. Read with `personSlot`, which is null
 * until then and for people who have left the group.
 */
export default function useGroupPeople(groupId: MaybeRefOrGetter<string | null | undefined>) {
  // Shared so a card deep in a list needs no member list of its own
  const slotsByGroup = useState<Record<string, Record<string, number>>>('group-person-slots', () => ({}))

  const registerPeople = (userIds: readonly string[]) => {
    const id = toValue(groupId)
    if (!id || userIds.length === 0) return
    slotsByGroup.value = { ...slotsByGroup.value, [id]: assignPersonSlots(userIds) }
  }

  const personSlot = (userId: string | null | undefined): number | null =>
    slotsByGroup.value[toValue(groupId) ?? '']?.[userId ?? ''] ?? null

  return { registerPeople, personSlot }
}
