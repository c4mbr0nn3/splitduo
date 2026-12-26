# fix: recover from failed and abandoned imports

## What
1. When an import cannot be started, everything chosen in the mapping step is lost. Going back a step does the same. (Failed start reproduced; going back found in the code.)
2. If the server answers without data, the import page shows its spinner forever.
3. An import that was analysed but never started stays "Pending" for good and cannot be continued or removed. Opening it with `?continue=<id>` stays on the first step (reproduced).
4. When a file cannot be read, the app only says that the analysis failed, without a reason or row number. A file with no data can still be taken to "Start Import".
5. Splitwise imports are listed as "Unknown" (seen in the app).
6. Durations over one second are wrong: 2.3 seconds is saved as 300 ms.

2, 4 and 6 were found by reading the code.

## Cause
1. `imports/add.vue` switches to the "importing" step before sending, which removes `ImportMappingForm.vue` from the page together with its choices.
2. `onMappingSubmit` only leaves that step on success or on an error, not when `importWithMapping` returns nothing.
3. The frontend expects status 5 ("Analysis complete"), but the backend `ImportStatus` enum ends at 4, so "Configure" never appears. `loadExistingImport` is also broken: it calls `useImportExport` after an `await`, where `useI18n` throws, and it assigns to computed values.
4. `ImportAnalysisDto` only has the file hash and the names it found, no errors, warnings or rows.
5. `importTypeMap` in `imports/index.vue` has no entry for 3.
6. `ImportProcessingJob.cs` saves `TimeSpan.Milliseconds` (the part below one second) in two places instead of `TotalMilliseconds`.

## Scope
- Keep the choices in the page, or keep the form mounted, until the import has started.
- Return to the mapping step when no data comes back.
- Decide whether an analysed import can be continued. If yes, add the status in the backend and load the import properly. If no, remove "Configure" and `?continue=`, and let people delete it. Uploaded files are cleaned up after 7 days, so an older import cannot be continued.
- Return a reason, with the row where possible, when a file cannot be read, and stop when there is nothing to import.
- Fix the type name and the duration. Durations already saved cannot be corrected.

## Done when
- [ ] A failed start keeps every choice in the mapping step
- [ ] The page never stays on the spinner after an answer
- [ ] No import stays "Pending" without a way forward
- [ ] A file that cannot be read says why
- [ ] Splitwise imports and long durations are shown correctly
