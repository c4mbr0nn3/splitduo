# CI Guide

> Read this before touching `ci/*.yml`, `.gitlab-ci.yml`, or CI scanner images.

## Structure

- CI lives in `ci/*.yml` — one file per concern, included from `.gitlab-ci.yml`.
- Add new CI concerns as a new file under `ci/` and include it in `.gitlab-ci.yml`.
- Stage order: `verify` (lint, typecheck, security scans) → `test` (unit + integration tests, emit per-suite coverage) → `coverage` (aggregate-coverage, owns the pipeline `coverage:` regex) → `build` (docker) → `release` (GitLab + GitHub releases).

## Runner Routing

- **Every job runs on GitLab.com shared runners for now**: `saas-linux-small-amd64`, except `build_arm64`, which needs the native `saas-linux-small-arm64`. No job uses the private `homelab` runner, because its disk is full — see Homelab Runner.
- This costs shared compute minutes, estimated from job durations: about 9 per `main` pipeline and 4 per MR, plus the Docker builds on tags.
- There is **no runner fallback**: a job whose tag is not served by an online runner stays pending until that runner returns.
- New jobs under `ci/` must declare `tags: [saas-linux-small-amd64]`. Do not rely on `.build_template` — it carries no tags, so each concrete build job must set its own.

## Image Pinning

- CI scanner/third-party images are pinned by digest (`image@sha256:...`) for supply-chain integrity.
- Bump the digest deliberately **after verifying the upstream image** — never use a bare mutable tag.

## Homelab Runner

The `homelab` runner has a small disk (11.7 GB) shared by every job container and all concurrent pipelines. It kept running out of space: first in the GB-scale jobs (v1.18.0-rc.2 and rc.3), then in `unit-tests` and `frontend-unit-tests` on 2026-12-27. The second kind can look like a flaky job: all tests pass, then the runner fails with a system failure during cleanup.

Before moving jobs back:

- Enlarge the disk and schedule image cleanup.
- Keep these on shared runners unless there are several GB free:
  - `security:trivy` peaks near 1.6 GB: a ~150 MB vulnerability DB that unpacks to ~1.4 GB. The `aquasec/trivy` image ships **no** DB, so `--skip-db-update` would fail, not save space.
  - `integration-tests` starts a `docker:29-dind` service, pulls Postgres and writes test databases.
- A preflight check for free space plus a `resource_group` was tried for those two and did not hold.
- Keep `build_amd64` on a shared runner: homelab has a degenerate cpuset that breaks .NET 10.0.12 Server GC during `dotnet publish` (`Failed to create CoreCLR, HRESULT: 0x8013200A` / "affinitize to 0 CPUs"). Revisit once the SDK bundles the fix (dotnet/runtime#133497, expected 10.0.13).

## Gotchas

- `ci/*.yml` is the per-concern split; `.gitlab-ci.yml` is the include root. Don't inline new pipeline concerns into `.gitlab-ci.yml` — add a new file under `ci/` and include it.
- Scanner/third-party images must stay digest-pinned; never replace a digest with a mutable tag like `:latest`.
- Tag rules match stable `vX.Y.Z` and/or RC `vX.Y.Z-rc.N` explicitly; do not reintroduce the old permissive regex.
- `ci/build.yml`'s `merge_manifest` decides tags with an explicit mutually-exclusive branch: RC → `:X.Y.Z-rc.N` + `:rc` (never `:latest`); stable → `:X.Y.Z` + `:latest`. Per-arch temp tags are namespaced with `$CI_PIPELINE_ID`.
- RC tags must be protected tags in GitLab (`v*-rc.*` glob pattern, "Allowed to create": Maintainers) so protected CI variables resolve on the RC pipeline.