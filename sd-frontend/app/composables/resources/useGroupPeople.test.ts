import { describe, it, expect } from 'vitest'
import useGroupPeople from './useGroupPeople'

describe('useGroupPeople', () => {
  it('shares the colors of a group between callers', () => {
    useGroupPeople('shared').registerPeople(['u2', 'u1'])

    expect(useGroupPeople('shared').personSlot('u2')).toBe(2)
  })

  it('has no color for someone outside the group', () => {
    const { registerPeople, personSlot } = useGroupPeople('outsider')
    registerPeople(['u1'])

    expect(personSlot('stranger')).toBeNull()
  })

  it('keeps groups apart', () => {
    useGroupPeople('one').registerPeople(['a', 'b'])
    useGroupPeople('two').registerPeople(['b'])

    expect(useGroupPeople('one').personSlot('b')).toBe(2)
    expect(useGroupPeople('two').personSlot('b')).toBe(1)
  })

  it('ignores an empty list instead of forgetting known colors', () => {
    const { registerPeople, personSlot } = useGroupPeople('kept')
    registerPeople(['a'])
    registerPeople([])

    expect(personSlot('a')).toBe(1)
  })
})
