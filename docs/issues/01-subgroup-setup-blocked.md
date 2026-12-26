# fix: allow adding members to a subgroup

## What
In a new group with subgroups, an admin cannot put anyone into a subgroup, because the "Add member" picker never appears.

## Why
Finalizing setup needs a subgroup with at least two people, and expenses need finalized setup. The group therefore cannot be used from the app. Groups that are already finalized can still add expenses.

## Steps to reproduce
1. Create a group with subgroups enabled and add a second member.
2. Open Members and create a subgroup.
3. There is no way to add a person to it, and finalizing stays unavailable.

Reproduced through the API: a new group gives its creator a one-person subgroup, and a new subgroup starts empty. The missing picker follows from the code below; the whole flow has not been clicked through.

## Cause
- `GroupsService` creates a one-person subgroup (`IsSingleton = true`) for the creator and for every member added later.
- `AliasMembersList.vue`, `availableMembers`: offers only members who are in no subgroup. Everyone is always in one, so the list is empty.
- `AliasesService.AssignMemberAsync`: already accepts a member of another subgroup, but leaves the old one-person subgroup behind, empty.

## Scope
- Frontend: also offer members of one-person subgroups (`alias.isSingleton`), except the subgroup being edited.
- Backend: when an assignment empties a one-person subgroup, soft-delete it, as `RemoveMemberAsync` does when it empties a subgroup.

Watch out: in a finalized group, the one-person subgroup may already have expenses, splits, settlements or recurring templates. Decide what happens to that history before deleting it, and check that balances do not change. Allowing the move only before finalizing is a safe first step.

## Done when
- [ ] In a new group with subgroups, an admin can create a subgroup, add two people, finalize it and add an expense, using only the app
- [ ] No empty one-person subgroup is left after a move
- [ ] Balances of a group with existing expenses are unchanged after a move, or the move is refused with a clear message
- [ ] Covered by a frontend test for the picker and by `AliasesTests.cs`
