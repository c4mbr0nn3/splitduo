# fix: small gaps in notifications and account security

## What
Small problems on the profile and two-factor pages, found by reading the code:
1. On an iPhone or iPad, the hint to add the app to the Home Screen never shows. People read that notifications are not supported instead.
2. Removing "This device" from the list of devices deletes it on the server only. The switch stays on although pushes stop, and the device registers itself again the next time the app starts.
3. Two devices with the same browser version and system both get the "This device" badge.
4. Without HTTPS, "Copy" for the two-factor secret does nothing.
5. When two-factor setup cannot start, the error is shown but also ends as an unhandled error in the console.
6. Enter does not submit the change password dialog, the two-factor code or the form that turns two-factor off.

## Cause
1. `showIosHint` in `NotificationSettings.vue` needs `canToggle`, which needs `isSupported`. Safari on iOS only offers push once the app is on the Home Screen, so the hint is hidden exactly when it is needed.
2. `removeSubscription` in `usePush.ts` leaves the browser subscription and `isSubscribed` as they are. `resubscribeIfNeeded` then saves the same subscription again.
3. `isCurrent` compares user agents instead of the subscription endpoint.
4. `copySecret` in `settings/2fa/setup.vue` uses `navigator.clipboard`, which browsers only offer on HTTPS and localhost.
5. `startSetup` does not catch the error that `initiateSetup` throws.
6. The buttons use `@click` and are not submit buttons of a form.

## Scope
- Show the hint on iOS when the app is not installed, instead of the "not supported" text.
- Use the full `unsubscribe` flow when the removed device is the current one, and find the current one by its endpoint.
- Hide "Copy" or tell the user when copying is not possible.
- Catch the setup error; the message is already shown.
- Make the main buttons submit buttons of their forms.

## Done when
- [ ] An iPhone in Safari shows how to add the app to the Home Screen
- [ ] Removing the current device turns the switch off, and it stays off after a restart
- [ ] Only the current device has the badge
- [ ] Enter submits the three forms
- [ ] Covered in `usePush.test.ts` where possible
