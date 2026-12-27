# feat: keep each person's colour stable within a group

## What
A member's colour comes from their position in the list of current members sorted by user id. When someone joins or leaves, other people's colours in that group can change. Colours also repeat after eight people.

## Why
People learn to recognise each other by colour, so it should not change under them.

## Cause
`useGroupPeople.ts` calculates the slot in the browser, because the UI overhaul could not change the backend.

## Scope
- Store a colour slot on `GroupMember`, assigned on join and kept while the person is a member.
- In the migration, give existing members the slot they have today: position by user id among current members.
- Return the slot wherever the API lists group members, and use it in `useGroupPeople` instead of calculating it.
- Decide what happens after eight people: keep repeating colours, or add more. New colours need at least 4.5:1 contrast with the dark text on them.

## Done when
- [ ] Adding or removing a member does not change anyone else's colour
- [ ] Existing groups keep their current colours after the migration
- [ ] The behaviour for more than eight people is decided and covered by a test
