import { describe, it, expect } from 'vitest'
import { assignPersonSlots, personFill, PERSON_COLOR_COUNT } from './personColor'

describe('assignPersonSlots', () => {
  it('gives the same slots whatever order the ids arrive in', () => {
    expect(assignPersonSlots(['c', 'a', 'b'])).toEqual(assignPersonSlots(['b', 'c', 'a']))
  })

  it('gives every person their own slot up to the number of colors', () => {
    const ids = Array.from({ length: PERSON_COLOR_COUNT }, (_, i) => `user-${i}`)

    expect(new Set(Object.values(assignPersonSlots(ids))).size).toBe(PERSON_COLOR_COUNT)
  })

  it('starts over when there are more people than colors', () => {
    const ids = Array.from({ length: PERSON_COLOR_COUNT + 1 }, (_, i) => `user-${i}`)

    expect(assignPersonSlots(ids)['user-8']).toBe(1)
  })

  it('counts a repeated id once', () => {
    expect(assignPersonSlots(['a', 'a', 'b'])).toEqual({ a: 1, b: 2 })
  })
})

describe('personFill', () => {
  it('puts ink text on a person color', () => {
    expect(personFill(2)).toBe('bg-person-2 text-ink')
  })

  it.each([null, undefined, 99])('is neutral for slot %s', (slot) => {
    expect(personFill(slot)).toBe('bg-accented text-toned')
  })
})
