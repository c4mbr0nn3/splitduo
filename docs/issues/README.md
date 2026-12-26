# Issue handoffs

Bugs and follow-ups found during the UI overhaul (`feat/ui-overhaul`, December 2026). None is implemented on that branch. Each file follows the issue template, plus what is known about the cause, so someone without context can pick it up. All of them also exist on `main`.

| # | Issue | Area | Priority | Evidence |
|---|---|---|---|---|
| [01](01-subgroup-setup-blocked.md) | A new group with subgroups cannot be set up | frontend + backend | High | partly reproduced |
| [02](02-percentage-split-blocks-saving.md) | Changing the amount blocks saving a percentage split | frontend | High | reproduced |
| [03](03-recurring-split-starts-empty.md) | New recurring expense starts with nobody selected | frontend | Medium | reproduced |
| [04](04-add-more-loses-split.md) | "Add & Add More" gives no feedback and loses the split | frontend | Medium | partly reproduced |
| [05](05-failed-loads-look-empty.md) | Failed loads look like empty data | frontend | Medium | from code |
| [06](06-expenses-tab-loads-twice.md) | Expenses tab loads its data twice | frontend | Low | from code |
| [07](07-subgroup-stats-without-balances.md) | Stats of a subgroup group have no balances | backend + frontend | Low | seen in the app |
| [08](08-translate-categories.md) | Category and payment mode names are always English | frontend | Low | seen in the app |
| [09](09-stable-person-colours.md) | Person colours can change when members change | backend + frontend | Low | known design limit |
| [10](10-receipt-upload-gaps.md) | Receipt upload: no gallery on phones, vague errors | frontend | Low | from code |
| [11](11-recurring-approval-gaps.md) | Recurring approvals: subgroup names missing, no confirmation on reject | frontend + backend | Medium | partly reproduced |
| [12](12-recurring-list-fails-with-two-paused.md) | Recurring page breaks after pausing two templates | backend | High | reproduced |
| [13](13-notifications-and-security-gaps.md) | Small gaps in notifications and account security | frontend | Low | from code |
| [14](14-import-flow-gaps.md) | Failed and abandoned imports cannot be recovered | frontend + backend | Medium | partly reproduced |
| [15](15-sign-in-error-messages.md) | Unclear or wrong messages when signing in or using an email link | frontend | Medium | partly reproduced |
| [16](16-email-change-discards-edits.md) | Changing a user's email discards unsaved edits | frontend | Low | reproduced |
| [17](17-page-language-not-set.md) | Page language is not set for screen readers | frontend | Medium | seen in the app |

"From code" means nobody has reproduced it yet: do that first.

01, 02 and 12 stop people from using part of the app, so consider them for the next release.

Two related bugs are already fixed on `feat/ui-overhaul` but not on `main`: the "Left the group" texts showed raw keys in both expense forms (`recurring.*` instead of `expenses.*`), and the link to finish subgroup setup opened `/groups/:id/aliases`, which does not exist.
