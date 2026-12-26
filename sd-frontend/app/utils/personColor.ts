export const PERSON_COLOR_COUNT = 8

// Written out in full because Tailwind only generates classes it can read in the source.
const PERSON_FILLS = [
  'bg-person-1',
  'bg-person-2',
  'bg-person-3',
  'bg-person-4',
  'bg-person-5',
  'bg-person-6',
  'bg-person-7',
  'bg-person-8',
] as const

const PERSON_RINGS = [
  'ring-person-1',
  'ring-person-2',
  'ring-person-3',
  'ring-person-4',
  'ring-person-5',
  'ring-person-6',
  'ring-person-7',
  'ring-person-8',
] as const

/**
 * Give each member of a group a color slot (1-based).
 *
 * User ids are UUIDv7, so sorting them orders people by account age. That makes
 * the result depend only on who is in the group, not on the order an endpoint
 * happens to return them in: every screen gets the same colors.
 */
export const assignPersonSlots = (userIds: readonly string[]): Record<string, number> => {
  const sorted = [...new Set(userIds)].sort()
  return Object.fromEntries(sorted.map((id, index) => [id, (index % PERSON_COLOR_COUNT) + 1]))
}

/** Fill and text classes for a slot; neutral for someone who is not in the group. */
export const personFill = (slot: number | null | undefined): string => {
  const fill = slot ? PERSON_FILLS[slot - 1] : undefined
  return fill ? `${fill} text-ink` : 'bg-accented text-toned'
}

/** Ring class for a slot, used around photos. */
export const personRing = (slot: number | null | undefined): string =>
  (slot ? PERSON_RINGS[slot - 1] : undefined) ?? 'ring-default'

/** CSS color for a slot, for charts that cannot take a class. */
export const personCssColor = (slot: number | null | undefined): string =>
  slot ? `var(--color-person-${slot})` : 'var(--ui-border-accented)'
