# pnpm upgrade notes

## Two pnpm areas

The root (`package.json`, release tooling, not shipped) and `sd-frontend/` (the shipped Nuxt app) each have their own manifest and lockfile. Neither is a workspace, so run `pnpm` in the area you are bumping. `website/` is a separate gitignored repo and out of scope.

The pnpm version itself is pinned in both `packageManager` fields, in every frontend job in `ci/verify.yml`, and in the `Dockerfile`; change them together. pnpm 12 also records its own version at the top of each `pnpm-lock.yaml`, so run `pnpm install --lockfile-only` in both areas after changing it. With `CI=true`, `--frozen-lockfile` fails on a lockfile that lacks the new version; without `CI` it silently rewrites the file, so a local pass proves nothing.

## Where pnpm settings live

Since version 11, pnpm reads only registry and auth settings from `.npmrc`, so the two settings in `sd-frontend/.npmrc` have no effect. Put new settings in `pnpm-workspace.yaml`, which pnpm reads even in a non-workspace project.

## Supply chain

Since version 11, pnpm prefers versions at least 24 hours old (`minimumReleaseAge`, a built-in default no repo file sets), for direct and transitive packages alike. If none fits the range, it installs the newer one and adds it to `minimumReleaseAgeExclude` in `pnpm-workspace.yaml`.

Check `git diff pnpm-workspace.yaml` after every bump. Keep an entry only when the new version carries a fix you need now, and remove it once that version is over a day old.

## Security fixes

Use `pnpm audit --fix update`, which changes the lockfile. Plain `pnpm audit --fix` writes `overrides` instead; add an override only when no parent release carries the fix.

## Lockfile review

Transitive packages can move silently inside a bump that looks mechanical. After bumping, read `git diff pnpm-lock.yaml` and triage any package that moved on its own merits. Watch the native builds (`esbuild`, `sharp`, `unrs-resolver`, `@parcel/watcher`): they are transitive, so `pnpm outdated` never lists them, and a major can fail the build through a binary mismatch that looks unrelated.

## Held versions

Hold `typescript` at 6.0.x until `@typescript-eslint` (`<6.1.0`) and `@volar/typescript` (`<7`) widen their peer ranges. pnpm only warns about a peer mismatch, and `pnpm update --latest` would jump past the hold. Check with `pnpm view @typescript-eslint/parser peerDependencies` and `pnpm view @volar/typescript peerDependencies`.

## Frozen during a bump

Change these settings in `sd-frontend/pnpm-workspace.yaml` deliberately, separately from a package bump, unless a security fix needs it:

- **`overrides`** — existing pins and widenings.
- **`allowBuilds`** — the packages approved to run install scripts.
- **`supportedArchitectures`** — dropping an entry breaks installs on that target.
