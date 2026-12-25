---
name: upgrade-dependencies
description: Upgrade existing dependencies in SplitDuo — NuGet backend, pnpm frontend, root release tooling. Use when bumping packages, checking for outdated ones, fixing a security advisory or CVE, or migrating across a major. For a library new to the project, use source-driven-development.
---

# Dependency Upgrades

Every bump runs one of two lanes; triage picks the lane. Both lanes end on the same floor.

Read the reference for the area before bumping in it:

- `references/dotnet.md` — before bumping any NuGet package.
- `references/pnpm.md` — before bumping any pnpm package, frontend or root.

## 1. Scan and triage

Enumerate outdated and vulnerable packages:

- **Backend** — from `sd-backend/`:
  - `dotnet list sd-backend.sln package --outdated --highest-minor` for same-major updates, then again without `--highest-minor` for majors. The plain form shows only the newest major and hides the patch below it.
  - `dotnet list sd-backend.sln package --vulnerable --include-transitive`
- **pnpm** — in the root (release tooling) and in `sd-frontend/`: `pnpm outdated`, then `pnpm audit`. Both exit 1 when they find something.

For a vulnerable transitive package, trace what pulls it in with `dotnet nuget why sd-backend.sln <package>` or `pnpm why <package>`. Bump the parent if its release carries the fix; otherwise pin the patched version directly. `.trivyignore` lists the findings already accepted, each with an expiry date.

Classify each package before touching anything:

- **mechanical** — a patch or minor within the same major. A runtime-critical package qualifies for patches only, and then the integration suite is required.
- **breaking** — a semver major, a minor of a runtime-critical package, a minor from an ecosystem that ships breaking changes in minors (`nuxt`, `@nuxt/ui`), or a surface with no test coverage.

The split exists because the failure modes differ: a mechanical bump fails loudly at build or typecheck, while a breaking bump can pass the build and still change runtime behavior. Runtime-critical means a package on the auth path (JWT, 2FA) or the data path (EF Core, Npgsql, CsvHelper).

Done when every direct package with an update, and every vulnerable package, carries a lane and a one-line reason.

## 2. Mechanical lane

Bump as the area's reference describes, then run the gates in §4.

## 3. Breaking lane

- Map the **contract** — the exact APIs, entry points, and package IDs the code depends on. Use a read-only search agent for the usage map if you have one (`explorer` in opencode, `Explore` in Claude Code); otherwise search directly.
- Research the migration from primary sources; treat prose docs as hypotheses.
- Prove it in a **throwaway worktree**: `git worktree add --detach ../splitduo-upgrade-<pkg>`. Install, bump, fix, and run the area's full gate there, and read the lockfile with `git diff`. A worktree rather than a copied folder, because the frontend scripts read `../docs` and the diff needs git.
- Verify the contract **from the artifact** — reflected signatures, real exports maps, release diffs — rather than trusting the changelog alone.
- When the surface has no test coverage, build a runtime probe and exercise it in a real browser or runtime.
- Apply the proven diff to the working branch, run §4 there, then remove the worktree.

Done when the contract is confirmed from the artifact and §4 is green on the working branch.

## 4. The floor (both lanes)

- **Backend gate** — from `sd-backend/`, one at a time, because parallel builds in one tree collide:
  1. `dotnet build`
  2. `dotnet test SplitDuo.Tests.Unit/SplitDuo.Tests.Unit.csproj`
  3. `./run-integration-tests.sh` (needs Docker or Podman), for every bump to a `SplitDuo.Core`, `SplitDuo.Api`, or `SplitDuo.Tests.Integration` package.
- **Frontend gate** — from `sd-frontend/`: `pnpm lint:fix`, `pnpm typecheck`, `pnpm test`, `pnpm test:contract`, `pnpm generate`. CI builds the production bundle automatically only on tags, so `pnpm generate` is what catches a broken build before a release.
- **Root gate** — from the repo root: `pnpm changelog:unreleased` and `pnpm exec commit-and-tag-version --dry-run`. Neither writes anything.
- **Vulnerability gate** — rerun the area's vulnerability scan from §1. When the bump fixes an advisory, that advisory is gone. `scripts/security.sh trivy` runs the same scan as CI, which fails on HIGH and CRITICAL.
- Commit only after the gates pass and the user approves; record a non-obvious call in the commit subject. When a gate goes red on the working branch, revert the manifest and lockfile together and stop rather than fixing forward in the same commit.
