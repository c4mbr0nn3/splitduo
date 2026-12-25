# .NET / NuGet upgrade notes

Run every `dotnet` command from `sd-backend/`.

## Bumping

- Versions are exact pins in each `.csproj`, with no central management. When a package appears in several projects, bump them all together.
- After editing, run `dotnet restore` and commit every changed `packages.lock.json`. CI restores in locked mode, so a stale lock fails the build, and Trivy reads only the lock files.
- To pin a patched transitive package, add a `PackageReference` for it in `SplitDuo.Core`; the other projects inherit it. Remove the pin once the parent package requires that version itself.

## Tests

Pass the explicit project path to `dotnet test`: a solution-wide run drags in the integration project, which needs a container engine.

## Risk flags

- **`PrivateAssets` / `IncludeAssets`** — `Microsoft.EntityFrameworkCore.Design` and similar are design-time only. Keep `PrivateAssets` set to `all` when bumping, or the package leaks into the app's runtime graph.
- **EF Core + Npgsql** — a bump can change query translation or migration behavior without failing the build. Bump the EF Core packages and the Npgsql provider as a set. To check for model drift: `dotnet ef migrations has-pending-model-changes --project SplitDuo.Core --startup-project SplitDuo.Api`.
- **OpenAPI cascade** — the backend's OpenAPI output feeds the frontend types. After bumping `Microsoft.AspNetCore.OpenApi` or `Microsoft.OpenApi`, run the backend in dev, export the spec from `http://localhost:8080/scalar/v1`, and diff it against `docs/api/splitduoapi-v1.yaml`. If it changed, replace that file with the export and run `pnpm gen:api` in `sd-frontend/`. `pnpm test:contract` can't see backend drift: it only compares the committed spec with the generated types.
