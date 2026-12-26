# fix: show an error when dashboard or group data fails to load

## What
When a request fails, three pages show something misleading instead of an error. Found by reading the code, not reproduced yet.

| Page | What the user sees |
|---|---|
| `pages/dashboard.vue` | "No groups yet" and an invitation to create the first one |
| `pages/groups/[id]/edit.vue` | An empty form. Saving it could overwrite the group's description with nothing |
| `pages/groups/[id]/invite.vue` | Only the page header |

## Scope
- Show the error state with Retry that the groups list, stats, members and settle pages already use.
- Call `restoreLostFocus()` after Retry.

Not doing: changes to the API or to how errors are reported in toasts.

## Done when
- [ ] With the request failing, each page shows an error with a working Retry
- [ ] The edit form is never shown without the group's data
- [ ] The dashboard shows "No groups yet" only after a successful, empty response
