import { describe, it, expect } from 'vitest'
import { personFill, personRing } from './personColor'

describe('personFill', () => {
  it('puts ink text on a person color', () => {
    expect(personFill(2)).toBe('bg-person-2 text-ink')
  })

  it.each([
    [8, 'bg-person-8 text-ink'],
    [9, 'bg-person-1 text-ink'],
    [16, 'bg-person-8 text-ink'],
    [17, 'bg-person-1 text-ink'],
  ])('starts over after eight colors: slot %i is %s', (slot, classes) => {
    expect(personFill(slot)).toBe(classes)
  })

  it.each([null, undefined, 0])('is neutral for slot %s', (slot) => {
    expect(personFill(slot)).toBe('bg-accented text-toned')
  })
})

describe('personRing', () => {
  it.each([
    [8, 'ring-person-8'],
    [9, 'ring-person-1'],
  ])('starts over after eight colors: slot %i is %s', (slot, ring) => {
    expect(personRing(slot)).toBe(ring)
  })

  it.each([null, undefined, 0])('is neutral for slot %s', (slot) => {
    expect(personRing(slot)).toBe('ring-default')
  })
})
