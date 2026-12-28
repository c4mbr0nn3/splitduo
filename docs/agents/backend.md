# Backend Guide — sd-backend

> Read this before modifying `sd-backend/`. Canonical source for backend conventions, patterns, and rules.

## Overview

.NET 10 REST API, vertical slice architecture. `SplitDuo.Api` (controllers, DTOs) + `SplitDuo.Core` (entities, data, infrastructure). PostgreSQL via EF Core, JWT auth with refresh rotation, Quartz.NET background jobs.

## Commands

- `dotnet run --project SplitDuo.Api` — dev on http://localhost:8080
- `dotnet ef migrations add <Name> --project SplitDuo.Core --startup-project SplitDuo.Api`
- Migrations auto-apply on startup (`Database.MigrateAsync()` in Program.cs)

## Structure

- `SplitDuo.Api/Features/` — vertical slices: `Aliases`, `Authentication`, `Categories`, `Common`, `Expenses`, `Exports`, `Groups`, `Imports`, `Invitations`, `PaymentModes`, `Receipts`, `Settlements`, `System`, `Users`, `Ai`
- Each slice: `Controllers/`, `Dto/`, optionally `Services/`
- `SplitDuo.Core/` — `Domain/` (entities, enums, interfaces), `Persistence/` (AppContext, UnitOfWork, interceptors), `Services/` (background jobs, imports, exports, email), `Options/` (IConfigureOptions pattern)
- `Common/Result.cs` — Result<T> pattern
- DI split: `Core/Extensions/ApiProgramExtensions.cs` (infra) + `Api/Extensions/ApiProgramExtensions.cs` (feature services)

## Key Patterns

### Vertical Slices
Each feature in `Features/` has `Controllers/`, `Dto/`, and optionally `Services/`. A feature owns its full stack from HTTP endpoint to business logic. Cross-cutting concerns live in `SplitDuo.Core`.

### Result Pattern
Services return `Result<T>` — never throw for business errors. Controllers call `HandleResult(result, "message")` which maps `Result` status codes to HTTP responses wrapped in `ApiResponseDto<T>`.

### Controller → Service → UnitOfWork Flow
Services **do not** call `SaveChangesAsync()` — the controller does, after checking `result.IsSuccess`. This keeps transaction control at the controller level.

### API Response Shape
`{ success, data, message?, error?, pagination? }` — see `ApiResponseDto<T>` for full shape.

### DTO Mapping
Manual mapping — no AutoMapper. DTOs have constructors that accept entities. **ID convention**: Entities have `int Id` (DB primary key) + `Guid Guid` (API-facing). DTOs expose `Guid` as `string`.

### Test Seams

Test projects may see internals through `InternalsVisibleTo` in the **project
file** only — never by widening the public API:
- `SplitDuo.Core` → `SplitDuo.Tests.Unit` (`SplitDuo.Core.csproj`)
- `SplitDuo.Api` → `SplitDuo.Tests.Integration` (`SplitDuo.Api.csproj`)

Members exposed this way are documented test seams: keep them `internal` and
explain why (see `PushHttpClient`'s internal constructor — bypassing its
transport guards in production would defeat the SSRF protection).

### Admin System Notifications
`Features/System/` — `GET`/`POST api/v1/admin/notifications` (SystemAdmin policy). To add a notification type: implement `INotificationProvider` (returns `{Type, TargetKey, Payload}`), register it in DI — `AdminNotificationsController` aggregates all providers and filters per-user dismissals (stored in jsonb `UserSettings.DismissedNotifications`, pruned on write). First provider: update check (`UpdateCheckBackgroundService` polls Docker Hub tags with GitHub raw `VERSION` fallback, daily; opt out via `SD_UPDATE_CHECK_DISABLED=true`).
- `ICurrentVersionProvider` is the single source for the running version — never call `Assembly.GetEntryAssembly()` for version checks elsewhere
- Dismissals are pending-only (404 for non-pending) + length-validated + capped (64 entries) — see `NotificationDismissalHelper`

### Admin List-Endpoint Pagination Convention
Admin/list endpoints follow the `ExpensesService` precedent for query clamps: `if (page < 1) page = 1; if (limit < 1 || limit > 100) limit = 20;` — an out-of-range `limit` **falls back to the default (20)**, it is not clamped to the boundary. Reference: `AiUsageService.GetUsageAsync`.

### Admin Endpoint Integration-Test Scaffolding
The first admin-endpoint integration test scaffolding lives in `Tests.Integration/AdminAiUsageTests.cs` with `TestDbSeeder` helpers (`GetAdminIntIdAsync`, `GetUserGuidAsync`, `GetUserIntIdAsync`, `SeedAiCallLogAsync`) and the 403/401 pattern (seed a `BaseUser` via `SeedUserAsync`, assert 403; unauthenticated `Client` asserts 401). Copy this style for new admin endpoints.

## Entity Model

Base classes: `AuditableEntity` (int Id, Guid Guid, long CreatedAt, long UpdatedAt — Unix seconds) → `AuditableAndSoftDeletableEntity` (+ long? DeletedAt).

Soft-deletable (`ISoftDeletableEntity`, `deleted_at`): User, Group, GroupMember, Expense, Alias, RecurringExpenseTemplate, RecurringExpenseInstance. Others: ExpenseSplit, ExpenseAliasSplit, RefreshToken, TwoFactorToken, Notification, InvitationToken, Import, AiCallLog. Global EF query filters hide soft-deleted rows for every implementation except `User` and `Alias` — both have history that outlives the soft delete (a deleted user's still-active groups; a soft-deleted alias' historical `ExpenseAliasSplit` rows). Every read path filters both explicitly where it must.

**Group lifecycle**: `Active → Archived → Deleted`. Archive is `groups.archived_at` (Unix seconds), not a delete — archived groups stay readable by id, are read-only (`Group.IsWritable()`), and can be unarchived or (later) deleted. `ArchiveGroupAsync`/`UnarchiveGroupAsync` are group-Admin-only and idempotent. No query filter hides archived groups: the two places that must leave them out (group list with `status=active`, user stats) say so with an explicit `ArchivedAt == null`. Archiving invalidates pending invitations and stops recurring generation and queued imports; all three share `IsWritable()`. Unarchiving skips the recurring periods missed while archived: each active template's `ResumeFrom` moves to its first occurrence strictly after today (never backwards), so nothing is generated for the unarchive day itself. Unarchive only moves `ResumeFrom`, so a period that was due before archiving but never generated is skipped too; paused templates are untouched and keep their own backfill/skip choice on resume.

Key conventions:
- `GroupMember.PersonSlot`: number (1, 2, 3, …) that decides the person's colour in the group. Every code path that adds a member must set it with `PersonSlotHelper.GetLowestFreeSlotAsync`; it never changes while they are a member, and leaving frees it. Any response that lists group members returns it. Null only for members added by an app version without the column.
- Tokens (refresh, 2FA, invitation, email change) stored as SHA256 hash, never plaintext
- Email addresses are trimmed/lowercased by `EmailNormalizer` on every write and lookup. `idx_users_email_lower` is a raw-SQL unique expression index on `lower(email) WHERE deleted_at IS NULL`, not an EF-modeled index — never replace it with a plain unique index on `Email`.
- `InvitationToken`: 48h expiry, `IsPending` computed, accept resolves ALL pending invitations for that email
- `Import.TempFile` (byte[]) cleared after processing
- `RefreshToken`: rotation chain via `ReplacedByToken`, reuse detection revokes all user tokens
- **Alias mode**: `Group.UseAliases` (immutable after creation) + `Group.AliasSetupFinalized` (admin-locked after setup). `Alias` (name, optional `IsSingleton`) groups `GroupMember`s; `Expense.PaidByAliasId` + `ExpenseAliasSplit` rows drive alias-level balances. Removing a member from an alias auto-creates a singleton alias. Expenses blocked until finalized.

Enums: `GlobalRole` (BaseUser=1, SystemAdmin=2), `GroupRole` (Member, Admin), `ExpenseCategory` (11 values), `PaymentMode` (5 values), `ImportStatus`, `ImportType` (Cospend, SplitDuo, Splitwise, SplitDuoAlias), `EmailTemplate` (11 values).

EF interceptors: `AuditSaveChangesInterceptor` (auto CreatedAt/UpdatedAt), `SoftDeleteSaveChangesInterceptor` (Delete → Modified + DeletedAt).

## Auth & Security

- JWT: 15-min access, 7-day refresh. Claims: sub (user GUID), email, firstName, lastName, role (GlobalRole int). Issuer and audience are always validated (bearer, refresh, 2FA challenge); `JwtOptionsSetup` resolves blank values to `SplitDuo`, so read them from `JwtOptions` only.
- Refresh rotation: old token revoked on refresh, ReplacedByToken chain. Reuse of revoked token → all user tokens revoked. New login revokes all existing.
- 2FA: TOTP + email codes (6-digit, 10-min) + backup codes (10, hashed). Login: password → RequiresTwoFactor flag → code → tokens.
- Authorization: single `"SystemAdmin"` policy. Group membership checked in services, not policies.
- Password reset: SHA256 token in TwoFactorToken (1h expiry, single-use). The token is the sole authority; `validate-reset-token` is read-only/idempotent; every token failure returns one generic error (no email lookup). See ADR-0004.
- Email change: admin-only and confirm-first. `PUT /users/me` and `PUT /users/{id}` reject `email` with 400. `POST /users/{id}/email-change` requires the acting SystemAdmin's current password and stores the pending address in `users.pending_email*`; the new address receives a 1h single-use SHA-256-hashed link. `POST /auth/confirm-email-change` is public/token-only and returns one generic error for every failure. Apply rotates `SecurityStamp`, revokes all refresh tokens, marks unused password-reset tokens used, and emails the old address. There is no self-service path. See ADR-0005.

## Invitations

- Existing user: admin types email → user found → added as GroupMember → notification sent
- New user: no user found → InvitationToken (SHA256, 48h) → email with registration link
- Accept: validates token → creates account → resolves ALL pending invitations for that email across all groups
- `AcceptInvitation` uses explicit transaction (intermediate save for User.Id before GroupMember insert)
- Resend: revokes old token, creates new one

## Configuration

Options pattern via `IConfigureOptions<T>` in `Core/Options/Setup/`. Env vars override appsettings. Classes: `AppOptions`, `DatabaseOptions`, `JwtOptions`, `SmtpOptions`, `AiOptions`. See `Setup/` folder for env var names.

## Background Jobs (Quartz.NET)

| Job | Schedule | Purpose |
|---|---|---|
| `EmailNotificationProcessingJob` | Every 2 minutes | Send queued emails (max 3 retries) |
| `RecurringExpenseGenerationJob` | Every 5 minutes | Generate due recurring expense instances (idempotent per period) |
| `EmailNotificationPruneJob` | Daily 01:00 | Delete sent emails > 30 days |
| `LogCleanupJob` | Daily 02:00 | Delete old Serilog DB entries |
| `RefreshTokenCleanupJob` | Daily 03:00 | Delete expired refresh tokens |
| `TempFileCleanupJob` | Daily 04:00 | Delete orphaned temp files |
| `ImportProcessingJob` | On-demand | Process CSV import (triggered by user action) |

In-memory job store, max 5 concurrent threads.

## Import/Export

Import (two-phase): Analyze (parse CSV, return unmatched) → Map (user provides mappings) → Process (Quartz job, background). Factory resolves importer by ImportType (keyed DI). `AbstractImportService` base; concrete: `CospendImportsService`, `SplitDuoImportsService`, `SplitwiseImportsService`, `SplitDuoAliasImportsService` (three-section CSV: aliases, members, expenses; `SplitDuoAliasCsvParser`).

Export: CSV only, CsvHelper. Normal mode: owers encoded as `email:amount|email:amount`. Alias mode (`group.UseAliases`): three-section CSV (aliases, members, expenses); alias splits encoded as `aliasName:amount|aliasName:amount`.

## Email

MailKit SMTP. Queue pattern: `INotificationService.EnqueueAsync()` → Notifications table → Quartz job sends every 2 min (max 3 retries). **Never call SmtpService directly** — use INotificationService.

Email-change notifications: `EmailChangeVerification` goes to the new address with the confirmation link; `EmailChanged` goes to the old address when the change applies. Both use the target user's `UiLanguage` (ADR-0005).

### Email Template Rules (`EmailTemplateProvider.cs`)

| Concern | Rule |
|---|---|
| **Subject** | No app-name prefix; action-oriented verbs; include dynamic content (group name, actor, code) where meaningful |
| **Greeting** | `Hi {FirstName},` for named recipients; `Hi there,` for anonymous (GroupInvitation) |
| **Sign-off** | `<p>— The SplitDuo Team</p>` on every email |
| **Security footer** | `<p>Didn't do this? Contact support immediately — your account may be at risk.</p>` on all password and 2FA change notifications |
| **CTAs** | First-person link text: "Reset my password", "Accept invitation", "View group" |
| **Expense line** | `{Title} &mdash; {amount:F2} &middot; {date:MMMM d, yyyy}` |
| **Body copy** | One purpose per paragraph; no verbose preambles ("This is a security notification to inform you that…") |

## Seeding

`DataSeederService` (IHostedService): if no users exist, creates SystemAdmin from AppOptions. In Production it **refuses to seed** (throws `InvalidOperationException`) when `SD_INITIAL_USER_PASSWORD` is missing, shorter than 15 chars, or a known-weak value. Development defaults (no env): `admin@splitduo.local` / `changeme123` (firstname "Super", lastname "Admin").

## Rules When Modifying This Code

- **Follow vertical slice pattern** — new features get their own folder under `Features/` with `Controllers/`, `Dto/`, `Services/`
- **Return `Result<T>` from services** — never throw for business errors, never return HTTP types
- **Controller saves** — call `unitOfWork.SaveChangesAsync()` in the controller after `result.IsSuccess`, not in the service
- **Manual DTO mapping** — no AutoMapper, use constructors that accept entities
- **Expose Guid, not int** — DTOs use `Guid.ToString()` for IDs
- **Use `IUnitOfWork`** for data access — don't inject `AppContext` directly in services
- **Indexes follow query shapes** — simple indexes via `[Index]` on the entity; partial (`HasFilter`) and mixed-sort indexes in `AppDbContext.OnModelCreating`. Add or drop an index only with an `EXPLAIN (ANALYZE, BUFFERS)` plan on realistic data. FK convention indexes (`created_by`, `invited_by_user_id`, …) cannot be removed without dropping the relationship.
- **Register services in the correct extension class** — Core infra in `Core/Extensions`, feature services in `Api/Extensions`
- **Use Options pattern** for configuration — never read `IConfiguration` directly in services
- **Use `INotificationService.EnqueueAsync()`** for emails — never call `SmtpService` directly
- **Timestamps are Unix `long`** — use `DateTimeOffset.UtcNow.ToUnixTimeSeconds()`
- **Soft-delete, don't hard-delete** — entities inheriting AuditableAndSoftDeletableEntity are soft-deleted by the interceptor; never manually set DeletedAt
- **Query filters hide soft-deleted rows** — `AppDbContext.OnModelCreating` registers `DeletedAt == null` for every `ISoftDeletableEntity` by reflection, so new entities inherit it. `IgnoreQueryFilters()` is not used in production code; if you genuinely need a deleted row, add it with a comment explaining why, and prefer excluding the entity from the filter set when the whole history must stay readable
- **Hash tokens before storage** — use HashUtils.Sha256() for refresh, 2FA, invitation tokens; never store raw tokens
- **AI features are optional** — guard with AiOptions.IsEnabled; receipt scanning silently unavailable if AI not configured
- **Quartz jobs are in-memory** — job state lost on restart; design jobs to be idempotent
- **JSON columns** — use `ComplexProperty().ToJson()` (in `AppContext.OnModelCreating`) for hot/evolving per-entity blobs like user settings; reserve the `[Column(TypeName = "jsonb")]` + manual `JsonSerializer` pattern (see `Import`) for cold, write-once metadata. Add new settings as properties with default initializers on the POCO, **but** any new **required member** (scalar or collection) of a `ToJson()` complex type MUST ship a backfill migration for existing rows — EF Core 10 materializes an absent JSON key as `null`, ignores the CLR initializer, and throws `NullRequiredComplexProperty` on save (dotnet/efcore#38625; fixed only in EF Core 12). Backfill with a right-biased merge (`'{"Key":default}'::jsonb || settings`, `settings` on the right so real values win) guarded by `jsonb_typeof(settings) = 'object'`; see `20261003083142_BackfillUserSettingsRequiredKeys`. This convention can be retired once the app targets EF Core ≥ 12.
- **Integration tests** — live in `SplitDuo.Tests.Integration`, use `WebApplicationFactory<Program>` + Testcontainers PostgreSQL (`postgres:17-alpine`). **Before running them, check which container engine exists** — `command -v docker` or `command -v podman`; the repo's machines have either, and the wiring differs (Podman needs the per-user socket plus `TESTCONTAINERS_RYUK_CONTAINER_PRIVILEGED=true`). Run with `./run-integration-tests.sh`, which does that preflight, picks Docker or rootless Podman, sets `DOCKER_HOST` + Ryuk env vars, and fails with the exact fix when neither engine (or the Podman socket) is available. The `SplitDuoApiFactory` (`ICollectionFixture`) overrides `AppDbContext` to the container, replaces the rate limiter with a no-op, removes Quartz + seeder hosted services, and seeds the admin user explicitly. `IntegrationTest` base class provides `CreateAuthenticatedClientAsync` (real login). Respawn resets the DB between tests.
- **Health endpoints** — `/health` is the public readiness probe: status-only body, cached DB check (10 s TTL, single-flight), 60/min per IP; `/health/live` is process-only and unlimited; `/health/details` is SystemAdmin-only. The `CachedHealthCheck` must be a DI singleton because `DefaultHealthCheckService` calls `registration.Factory` with a fresh scope on every evaluation — a factory-created cache would be per-request. Any new health check must stay behind the cache and must not run a database roundtrip per request.
- **Prefer TDD where practical** — write the test first (or alongside) for new features and bug fixes. Integration tests are the primary tool; the red-green loop is slower (container startup) so "test-first" rather than strict TDD is the bar. Skip TDD for things that are hard to test in isolation (migrations, EF config, DI wiring).
- **Add tests when modifying untested code** — when changing behavior in code that lacks test coverage, add integration tests covering the behavior you're modifying. Scope tests to the change, not the whole file.
- **Verify before commit** — run `dotnet build` before every commit (catches compile errors). Run `./run-integration-tests.sh` before push/merge or when touching code that has existing tests. Never commit if the build fails.
- **Commit `packages.lock.json` changes** — `Directory.Build.props` enables `RestorePackagesWithLockFile`. Any `PackageReference` change must be followed by `dotnet restore`, and the regenerated per-project lock file committed: `security:trivy` scans those lock files (it cannot read `.csproj`), and CI restores in locked mode, so a stale lock fails the build rather than silently leaving the scan blind.
- **Tests must surface bugs, never hide them** — a test covering buggy behavior must assert the CORRECT behavior and be allowed to FAIL, not be tweaked to pass against the buggy output. A passing test that documents current buggy behavior is an anti-pattern: it hides the bug and silences the regression signal. Mark such tests with a `// BUG: ...` comment explaining the defect and that the test is EXPECTED TO FAIL until the bug is fixed. Never use `[Fact(Skip = ...)]` for this — skipped tests are invisible. The failing test is the tracker.
- **Anonymous credential flows must not branch on account existence** — resolve the capability token first, then the account, and return one generic status/body for every failure. Never key the branch on a submitted email (see ADR-0004). Login must look the account up, so it returns one answer for unknown, wrong password and locked, always does exactly one password hash check, and names the lock only in the log (see ADR-0006).
- **Endpoints that take an account email** — add `[ServiceFilter<AccountRateLimitFilter>]` next to the IP policy, and `IAccountRequest` on the body DTO, so they count for that account (see ADR-0007). Never read the body in middleware to find a value: model binding may understand the same request differently.
- **401 means the session is not valid** — for a signed-in endpoint that asks for a password again, answer 400 when it is wrong: the frontend refreshes the session and repeats any request that gets a 401.
- **Email is not a profile field** — never accept `email` on `PUT /users/me` or `PUT /users/{id}`. Email changes go through the admin-initiated verified flow (`POST /users/{id}/email-change` + `POST /auth/confirm-email-change`); re-adding the field re-opens the account-takeover path.
- **Validate enum values from JSON payloads** — `System.Text.Json` accepts out-of-range integers for enum fields by default (e.g., `{ "globalRole": 99 }` deserializes to `(GlobalRole)99` without error). Always add `Enum.IsDefined(value)` check in the service after `HasValue`/null checks, or use `[Range]` validation on the DTO. String-based enum fields parsed via `Enum.TryParse` are safe (reject invalid strings), but numeric enum fields are not.
- **Last-admin guard ordering** — when implementing role-change guards, the self-demotion guard (`currentUserId == targetUserId`) makes the last-admin guard (`adminCount <= 1`) unreachable via the API: if the caller is a different admin, `adminCount >= 2`. Keep the last-admin guard as defense-in-depth, but don't write tests that expect to trigger it through the normal API path — test the "demote one of two admins succeeds" scenario instead.
- **i18n — all user-facing strings via `IStringLocalizer<T>`** — never hardcode English in `Result.BadRequest/Unauthorized/NotFound` calls or validation attributes. Inject `IStringLocalizer<ServiceName>` and use `_loc["Key"]`. `.resx` files live in `Resources/{namespace-path}/{TypeName}.{culture}.resx` (en base + .it). Core services need `[assembly: ResourceLocation("Resources")]` + `[assembly: RootNamespace("SplitDuo.Core")]` in `Properties/AssemblyInfo.cs`. Keep en/it key sets identical.
- **i18n — JWT `lang` claim** — issued at login from `UserSettings.UiLanguage`, re-issued by the settings endpoint when `uiLanguage` changes. Culture resolution: custom `RequestCultureProvider` parses the JWT `lang` claim from the raw `Authorization: Bearer` header (runs before `UseAuthentication`, so `context.User` is empty). Falls through to `Accept-Language` for unauthenticated endpoints. Supported: `en` (default), `it`.
- **i18n — email templates are file-based** — `SplitDuo.Core/EmailTemplates/{lang}/{TemplateKey}.html` (embedded resources), 11 templates × 2 languages. Subject stored as `<!-- SUBJECT: ... -->` HTML comment on line 1. Placeholders use `{{PropertyName}}` mustache syntax matching `ITemplateModel` properties; values are HTML-escaped. `IEmailTemplateProvider.Render(model, language)` falls back to `en` if the requested language file is missing. Pass the recipient's `UiLanguage` for authenticated users, `"en"` for new-user invitations.
- **i18n — supported languages are centralized** — `SplitDuo.Core/Localization/SupportedLanguages` is the single source of truth. Use `SupportedLanguages.IsSupported()` for validation, `SupportedLanguages.Normalize()` for silent fallback, `SupportedLanguages.Cultures` for culture registration, and `SupportedLanguages.Default` for the default. Adding a language is a one-line edit to `SupportedLanguages.All` + translation files. Never hardcode `"en" or "it"` allowlists.
- **Settlements are typed expenses** — `ExpenseTypeId == Settlement` + category `Settlement` (12), created only via `SettlementsService`; normal expense create/update rejects the category, `GET /categories` hides it. Excluded from group spending stats only (`GetGroupStatsAsync`); included in balances, net-position, and CSV export (importer round-trips the type flag).