/**
 * Text color for a net balance: owed, owing, settled. Only net balances are
 * colored; shares, totals and amounts paid stay neutral so that color always
 * answers "am I up or down?".
 */
export const balanceTone = (balance: number | string): 'text-success' | 'text-error' | 'text-highlighted' => {
  const cents = Math.round(Number(balance) * 100)
  if (cents > 0) return 'text-success'
  if (cents < 0) return 'text-error'
  return 'text-highlighted'
}
