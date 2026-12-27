import { describe, it, expect } from 'vitest'
import useGroupPeople from './useGroupPeople'

describe('useGroupPeople', () => {
  it('shares the stored slots of a group between callers', () => {
    useGroupPeople('shared').registerPeople([{ id: 'u1', personSlot: 4 }, { id: 'u2', personSlot: 2 }])

    expect(useGroupPeople('shared').personSlot('u1')).toBe(4)
    expect(useGroupPeople('shared').personSlot('u2')).toBe(2)
  })

  it('reads group members, which are identified by their user id', () => {
    const { registerPeople, personSlot } = useGroupPeople('members')
    registerPeople([{ userId: 'u1', personSlot: 3 }])

    expect(personSlot('u1')).toBe(3)
  })

  it('gives someone the same slot from a list that misses other members', () => {
    const { registerPeople, personSlot } = useGroupPeople('partial')
    registerPeople([{ id: 'c', personSlot: 3 }])

    expect(personSlot('c')).toBe(3)
  })

  it('has no slot for someone outside the group', () => {
    const { registerPeople, personSlot } = useGroupPeople('outsider')
    registerPeople([{ id: 'u1', personSlot: 1 }])

    expect(personSlot('stranger')).toBeNull()
  })

  it.each([undefined, null])('has no slot for someone whose stored slot is %s', (missing) => {
    const { registerPeople, personSlot } = useGroupPeople('missing')
    registerPeople([{ id: 'u1', personSlot: missing }])

    expect(personSlot('u1')).toBeNull()
  })

  it('forgets someone who is no longer in the list', () => {
    const { registerPeople, personSlot } = useGroupPeople('left')
    registerPeople([{ id: 'a', personSlot: 1 }, { id: 'b', personSlot: 2 }])
    registerPeople([{ id: 'a', personSlot: 1 }])

    expect(personSlot('b')).toBeNull()
  })

  it('keeps groups apart', () => {
    useGroupPeople('one').registerPeople([{ id: 'b', personSlot: 2 }])
    useGroupPeople('two').registerPeople([{ id: 'b', personSlot: 1 }])

    expect(useGroupPeople('one').personSlot('b')).toBe(2)
    expect(useGroupPeople('two').personSlot('b')).toBe(1)
  })

  it('ignores an empty list instead of forgetting known slots', () => {
    const { registerPeople, personSlot } = useGroupPeople('kept')
    registerPeople([{ id: 'a', personSlot: 1 }])
    registerPeople([])

    expect(personSlot('a')).toBe(1)
  })
})
