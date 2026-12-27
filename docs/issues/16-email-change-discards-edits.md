# fix: keep unsaved edits when an admin changes a user's email

## What
On the Edit User page, changing the email address discards name edits that were not saved yet. The role is probably reset too, because the same code sets it.

Reproduced with simulated answers: "Lucas" went back to "Luca".

## Cause
After the change, `reloadUser` in `admin/users/[id]/edit.vue` replaces `initialData`, and `UserForm.vue` resets its fields whenever that changes.

## Scope
- After an email change, update only the pending email and leave the form fields alone.

## Done when
- [ ] Name and role edits survive an email change
- [ ] The pending email shows right away
