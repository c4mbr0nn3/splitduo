# feat: show balances in the stats of subgroup groups

## What
The Stats tab of a group with subgroups has no balances. It shows one line with a link to the settlements instead.

## Cause
`BalancesService`, group stats: for these groups it calculates the subgroup balances and then returns an empty list, because the response only has room for balances per person. The calculated value is not used.

## Scope
- Return subgroup balances in the group stats response, in a separate field so existing clients keep working. If that is not wanted, remove the unused calculation.
- Show them in `StatsTab.vue`. `AliasBalanceCard.vue` exists and is already restyled, but nothing renders it today, so check it visually.
- Export the OpenAPI spec and run `pnpm gen:api`.

## Done when
- [ ] Stats of a subgroup group list each subgroup's balance, matching the group page
- [ ] A group with only settlements shows its balances too
- [ ] Normal groups are unchanged
- [ ] Covered in `BalancesTests.cs`
