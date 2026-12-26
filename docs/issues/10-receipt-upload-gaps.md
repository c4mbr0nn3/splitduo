# fix: close the gaps in receipt upload

## What
Small problems around receipts, found by reading the code:
1. On many phones, scanning opens the camera directly, so a photo already in the gallery cannot be used.
2. A file that is too large or of an unsupported type is only refused by the server, and the message does not say why.
3. A failed scan always shows the same general message, whatever the server answered.
4. Thumbnails that are still loading are requested again on every re-render.

## Cause
1. `ScanReceiptButton.vue`: the file input has `capture="environment"`. Phones differ in how they treat it, so check on a real iPhone and Android phone.
2. `ExpenseForm.vue`, `onAttachmentSelected()`: no size or type check before the upload. The `accept` attribute is only a hint.
3. `useReceiptScan.ts`: the catch block replaces every error with `toasts.receipts.scanFailed`.
4. `ExpenseAttachmentsList.vue`, `thumbnailUrl()`: caches a URL only once it has loaded, and is called from the template.

## Scope
- Remove `capture`, so the phone offers both the camera and the gallery.
- Check size and type before uploading, with the backend's limits, and say which limit was exceeded.
- Show the server's reason for a failed scan when it is meant for users, such as a usage limit.
- Remember requests in progress, so each thumbnail is fetched once.

## Done when
- [ ] On iPhone and Android, scanning offers both the camera and an existing photo
- [ ] A refused file is named with the reason, before any upload starts
- [ ] A failed scan shows a specific reason when the server gives one
- [ ] Each thumbnail is requested once
