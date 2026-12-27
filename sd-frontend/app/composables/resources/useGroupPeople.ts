import type { MaybeRefOrGetter } from 'vue'

/** Someone from a response that lists group members: a member (`userId`) or a person inside a balance or subgroup (`id`). */
interface GroupPerson {
  readonly id?: string
  readonly userId?: string
  readonly personSlot?: number | string | null
}

/**
 * The color slot of each person in a group, as stored on their membership.
 *
 * Call `registerPeople` with everyone a page has loaded (members, balances,
 * subgroup members). Each call replaces the previous list, so someone who has
 * left the group loses their color. Read with `personSlot`, which is null for
 * people who are not in the list or have no stored slot.
 */
export default function useGroupPeople(groupId: MaybeRefOrGetter<string | null | undefined>) {
  // Shared so a card deep in a list needs no member list of its own
  const slotsByGroup = useState<Record<string, Record<string, number>>>('group-person-slots', () => ({}))

  const registerPeople = (people: readonly GroupPerson[]) => {
    const group = toValue(groupId)
    if (!group || people.length === 0) return

    const slots: Record<string, number> = {}
    for (const person of people) {
      const personId = person.userId ?? person.id
      if (personId && person.personSlot) slots[personId] = Number(person.personSlot)
    }
    slotsByGroup.value = { ...slotsByGroup.value, [group]: slots }
  }

  const personSlot = (userId: string | null | undefined): number | null =>
    slotsByGroup.value[toValue(groupId) ?? '']?.[userId ?? ''] ?? null

  return { registerPeople, personSlot }
}
