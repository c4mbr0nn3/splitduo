# fix: set the page language for screen readers

## What
The page never says which language it is in: `<html lang>` is empty. A screen reader may read the Italian app with an English voice, and the browser may offer to translate it or hyphenate it wrongly.

Seen on the sign-in pages; nothing in the app sets it, so it applies everywhere.

## Scope
- In `app.vue`, set `htmlAttrs.lang` (and `dir`) with `useHead` from the active language, so it follows a language switch.
- Remove the `lang` on the root of `components/auth/AuthPage.vue`, which was only needed for hyphenation.

## Done when
- [ ] `<html lang>` is `en` or `it` on every page, and changes with the language
