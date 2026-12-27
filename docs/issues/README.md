# Issue handoffs

Bugs and follow-ups found during the UI overhaul (`feat/ui-overhaul`, December 2026). None is implemented on that branch. Each file follows the issue template, plus what is known about the cause, so someone without context can pick it up. All of them also exist on `main`.

| # | Issue | Area | Priority | Evidence |
|---|---|---|---|---|
| [03](03-recurring-split-starts-empty.md) | New recurring expense starts with nobody selected | frontend | Medium | reproduced |
| [05](05-failed-loads-look-empty.md) | Failed loads look like empty data | frontend | Medium | from code |
| [07](07-subgroup-stats-without-balances.md) | Stats of a subgroup group have no balances | backend + frontend | Low | seen in the app |
| [10](10-receipt-upload-gaps.md) | Receipt upload: no gallery on phones, vague errors | frontend | Low | from code |
| [11](11-recurring-approval-gaps.md) | Recurring approvals: subgroup names missing, no confirmation on reject | frontend + backend | Medium | partly reproduced |
| [13](13-notifications-and-security-gaps.md) | Small gaps in notifications and account security | frontend | Low | from code |
| [14](14-import-flow-gaps.md) | Failed and abandoned imports cannot be recovered | frontend + backend | Medium | partly reproduced |
| [15](15-sign-in-error-messages.md) | Unclear or wrong messages when signing in or using an email link | frontend | Medium | partly reproduced |
| [16](16-email-change-discards-edits.md) | Changing a user's email discards unsaved edits | frontend | Low | reproduced |
| [18](18-group-change-keeps-split-and-payer.md) | Changing group in a new expense keeps the old split and payer | frontend | Medium | reproduced in a test |
| [19](19-percentage-before-amount-starts-at-zero.md) | Switching to percentages before typing an amount gives 0% | frontend | Low | reproduced in a test |

"From code" means nobody has reproduced it yet: do that first.

Two related bugs are already fixed on `feat/ui-overhaul` but not on `main`: the "Left the group" texts showed raw keys in both expense forms (`recurring.*` instead of `expenses.*`), and the link to finish subgroup setup opened `/groups/:id/aliases`, which does not exist.
