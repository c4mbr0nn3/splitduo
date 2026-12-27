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

/** Slots have no upper limit but the colors do, so slot 9 shows color 1 again. */
const classForSlot = (classes: readonly string[], slot: number | null | undefined): string | undefined =>
  slot ? classes[(slot - 1) % classes.length] : undefined

/** Fill and text classes for a slot; neutral for someone who is not in the group. */
export const personFill = (slot: number | null | undefined): string => {
  const fill = classForSlot(PERSON_FILLS, slot)
  return fill ? `${fill} text-ink` : 'bg-accented text-toned'
}

/** Ring class for a slot, used around photos. */
export const personRing = (slot: number | null | undefined): string =>
  classForSlot(PERSON_RINGS, slot) ?? 'ring-default'
