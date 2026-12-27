# Frontend Guide — sd-frontend

> Read this before modifying `sd-frontend/`. Canonical source for frontend conventions, patterns, and rules.

## Overview

Nuxt 4 SPA (ssr: false), Vue 3 Composition API, Nuxt UI v4, TailwindCSS v4. No Pinia.

## Commands

- `pnpm dev` — http://localhost:3000
- `pnpm generate` — static build → `.output/public/` (deployed into backend wwwroot)
- `pnpm lint:fix` — **run after every implementation** before considering task done
- `pnpm typecheck` — **run after every implementation** before considering task done (`nuxt prepare && vue-tsc --noEmit`)
- `pnpm gen:api` — regenerate `app/types/api.d.ts` from `docs/api/splitduoapi-v1.yaml` (run after OpenAPI spec changes)
- `pnpm test` — run Vitest suite once (CI mode); **run after every implementation** before considering task done
- `pnpm test:watch` — Vitest watch mode (dev)
- `pnpm test -- <path>` — run a single test file: `pnpm test app/utils/currency.test.ts`
- `pnpm test:contract` — checks that `app/types/api.d.ts` matches the committed OpenAPI spec (takes seconds; also runs in CI)

## Testing

Vitest + happy-dom + @vue/test-utils + @nuxt/test-utils. No E2E (Playwright excluded — Fedora breakage; API contract enforced by generated types + backend integration tests).

- **Run `pnpm test` before considering any frontend task done** (alongside `pnpm lint:fix` + `pnpm typecheck`)
- **Add or update tests when changing logic in `app/utils/` or `app/composables/`** — this is the agent quality boundary
- **Colocate tests next to source** — `<file>.test.ts` in the same directory as the source file
- **Mock at boundaries, not internals** — mock `useApi` (for resource composables) or `$fetch.raw` (for useApi tests), `useI18n`, `useNotifications`; never mock pure utils — call them directly
- **Prefer real implementations over mocks** — mock only at external boundaries (network, auth, Nuxt runtime)
- **Test observable behavior** (return values, state changes, toast calls, api call args), not implementation details (which internal methods were called)
- **One behavior per `it`**, descriptive spec-style names (`it('rejects empty titles', ...)`), Arrange-Act-Assert layout, DAMP over DRY
- **No snapshot tests**; no `any`; no `@ts-ignore`; follow project TS rules
- **Nuxt runtime stubs** live in `vitest.setup.ts` — mocks `#app/composables/state`, `#app/composables/cookie`, `#app/nuxt`, `#app/composables/router`, `#app/composables/error` at module level (auto-import transform bypasses `vi.stubGlobal`)
- **Singleton composables** (`useCategories`, `usePaymentModes`, `useAiStatus`) — use `vi.resetModules()` + dynamic `import()` in `beforeEach` to reset module-level state between tests
- **What NOT to test** — Nuxt UI v4 internals (upstream-tested), ApexCharts rendering, PWA lifecycle, route middleware (5-line guards)
- **When to revisit E2E** — only if payment flows or cross-system user journeys appear that unit/composable tests can't catch. The cold-start auth restore + proactive refresh flow (plugin → composable → API → refresh → retry) is the first E2E candidate if regressions appear there.
- **Flaky tests must be fixed immediately or skipped with a `// FIXME: flaky` + issue** — never leave a test red. A flaky suite erodes trust and makes developers ignore failures.
- **Never bypass `readonly()` with `toRaw()` in tests** — if you need to set state, the composable should expose a setter (e.g. `setPagination`). If it doesn't, add one to the source rather than reaching into internals.
- **For singleton tests, bump `testTimeout` in `vitest.config.ts`** rather than using `beforeAll` warm-up hacks. The dynamic-import transform cost can exceed the default 5s timeout on first load.

## Tech Stack

- Nuxt 4 (`^4.4.8`), Nuxt UI v4 (`^4.9.0`), TailwindCSS v4, **TypeScript** (`strict: true`, `verbatimModuleSyntax: true`)
- Icons: Lucide + Simple Icons (`@iconify-json/*`)
- ApexCharts (`apexcharts` + `vue3-apexcharts`) — group statistics charting. Tree-shaken via `vue3-apexcharts/core` in `plugins/apexcharts.client.ts`: only the `bar` chart type and the `toolbar` feature are imported. Add new chart types/features there if a chart needs them.
- PWA (`@vite-pwa/nuxt`) — installable app, offline support, auto-update
- uqr — QR code generation for 2FA
- `openapi-typescript` — generates `app/types/api.d.ts` from OpenAPI spec (dev-only, zero runtime cost)
- ESLint (`@nuxt/eslint` with stylistic rules, includes `@typescript-eslint`)

## Structure

- `app/types/` — `api.d.ts` (generated from OpenAPI spec via `pnpm gen:api`), `domain.ts` (friendlier aliases + envelope types + alias-mode unions + hand-write exceptions for `ImportAnalysis`/`KeyValue`/`BalanceSummary`/`BalanceSuggestion`)
- `app/components/` — auto-imported, folder nesting = name prefix (`groups/ExpenseCard.vue` → `<GroupsExpenseCard />`). Subfolders: `admin/`, `auth/`, `dashboard/`, `expenses/`, `groups/` (+ `members/`), `layout/`, `push/`, `recurring/`, `settings/`, `system/`, `ui/` (primitives)
- `app/composables/` — `api/base.ts` (useApi, incl. `getBlob` for binary downloads), `auth/` (useAuth, useAuthToken, use2FA), `resources/` (one per entity, incl. `useAliases`, `useGroupPeople`), `ui/` (useModal, useChartTheme), `utils/` (useNotifications, useErrorHandling, usePagination, useDebounceSearch), `index.ts` (barrel)
- `app/pages/` — file-based routing, nested folders = nested routes
- `app/middleware/` — `auth.ts` (redirect to / if not authenticated), `admin.ts` (redirect to /dashboard if not admin)
- `app/plugins/` — `auth.client.ts` (restores auth state on app start), `auth-refresh.client.ts` (proactive token refresh: timer + visibilitychange), `apexcharts.client.ts` (registers ApexCharts globally)
- `app/utils/` — currency, date, enumUtils, jwt, userRoles, withMinDuration, personColor, balanceTone, restoreLostFocus, focusFirstError

## API Layer

`useApi()` (`composables/api/base.ts`) wraps `$fetch` with auth headers. Dev: `http://localhost:8080/api/v1`, prod: `/api/v1`. Errors keep the response body in `data`, and `noConnection` is true when no answer arrived. Methods: `get<T>()`, `getPaginated<T>()`, `post<T>()`, `put<T>()`, `delete()`, `getBlob()`. **Never call `$fetch` directly** — always use `useApi()`. Two distinct envelope types: `ApiEnvelope<T>` (non-paginated) vs `PaginatedEnvelope<T>` (paginated) — use `getPaginated<T>()` for paginated endpoints.

Backend response shape: `{ success, data, error, pagination }` — see `docs/agents/backend.md` for details. Types generated from OpenAPI spec in `app/types/api.d.ts`.

## Composable Patterns

**Resource composables** (`resources/`): one per entity. Internal state via `ref()`, exposed via `readonly()`. `isLoading` on every async op. Errors caught internally → `useNotifications().showError()`. `useExpenses(groupId)` accepts reactive params via `toRef()`.

**Singleton composables** (`useCategories`, `usePaymentModes`): global `ref()` declared outside function — shared across callers, auto-fetches on first use.

**Auth**: `useAuthToken` (token in `useState` bridged to `useCookie` for persistence — synchronous shared source of truth; the 7d cookie `maxAge` is intentional because `/auth/refresh` needs the expired JWT), `useAuth` (login/logout/refresh, user in cookie + `useState('user')`, exposes `isAuthenticated`/`isGlobalAdmin`), `use2FA` (TOTP/backup/email flow). Proactive refresh via `plugins/auth-refresh.client.ts` (timer + `visibilitychange`); `utils/jwt.ts` decodes `exp` for scheduling.

**Utility**: `useNotifications` (toast wrapper), `useErrorHandling`, `useFailureMessage` (error → words for people), `usePagination` (factory), `useDebounceSearch` (@vueuse/core), `useModal` (Nuxt UI useOverlay, returns Promise<boolean>), `useChartTheme`, `useSmartBack(parentRoute)` (smart back nav — `router.back()` if in-app history exists, else `navigateTo(parentRoute, { replace: true })`; powers `UiCardHeader`'s `backTo` prop and page-level cancel handlers).

## Component Conventions

- `<script setup lang="ts">` only. Props via type-based `defineProps<Props>()` + `withDefaults` (not runtime validators). Emits via `defineEmits<{ 'event': [args] }>()`. Model via `defineModel<Type>({ ... })`.
- Auto-imported: folder nesting = name prefix (`groups/ExpenseCard.vue` → `<GroupsExpenseCard />`)
- Use Nuxt UI components (`UButton`, `UInput`, `UCard`, `UModal`) — don't build custom equivalents
- Forms emit `@submit` and `@cancel`
- Extract into components when template chunk has clear responsibility or repeats. Primitives → `components/ui/`, domain → feature folder

## TypeScript

The frontend is fully TypeScript — no `.js`/`.jsx` source files. `tsconfig` (Nuxt-generated) is `strict: true`, `verbatimModuleSyntax: true`, `noUncheckedIndexedAccess: true`. ESLint enforces `@typescript-eslint/no-explicit-any` as an error.

- **`<script setup lang="ts">` only** for new `.vue` files — no plain `<script setup>`
- **Type-based macros** — `defineProps<Props>()` + `withDefaults`, `defineEmits<{...}>()`, `defineModel<T>()` (not runtime validator objects)
- **`import type`** for type-only imports (`verbatimModuleSyntax: true` is on) — `import type { Foo }` or `import { type Foo }`
- **No `any` — avoid it wherever possible.** ESLint `@typescript-eslint/no-explicit-any` is on (error). Prefer, in order:
  - `unknown` + narrowing (`typeof`, `in`, `instanceof`) for opaque/untrusted values
  - generics for reusable, type-preserving code
  - explicit interfaces/types for known shapes
  - `Record<string, unknown>` for bag-of-props, not `Record<string, any>`
  - `as const` / `satisfies` for literal inference
  - Only as a last resort, with a `// eslint-disable-next-line @typescript-eslint/no-explicit-any -- <reason>` comment explaining why no alternative works
- **No `as unknown as X` double-casts** unless bridging a genuinely untyped boundary (e.g. generated types, `$fetch` internals) — and add a one-line comment. Prefer fixing the source type or using a typed helper.
- **No `@ts-ignore`** — use `@ts-expect-error` with a reason comment if a suppression is truly unavoidable (it errors out once the underlying type is fixed, unlike `@ts-ignore` which silently rots).
- **No non-null assertion (`!`)** on values that can legitimately be `undefined`/`null` — narrow with `if (x)` / `??` / optional chaining instead. `!` is acceptable only on framework invariants that cannot be typed (e.g. a Nuxt auto-import known to exist), with a comment.
- **Error handling** — `catch (error)` blocks use `unknown` + narrowing (`typeof error === 'object' && 'statusCode' in error`). Never `catch (error: any)`.
- **Domain types** in `app/types/domain.ts` (re-exported from generated `app/types/api.d.ts` with friendlier names + `WithRequired` narrowing). Generated types are the source of truth — regenerate with `pnpm gen:api` after OpenAPI spec changes. Do NOT edit `api.d.ts` by hand
- **API layer** — `useApi().get<T>()` for non-paginated, `useApi().getPaginated<T>()` for paginated endpoints. Two distinct envelope types (`ApiEnvelope<T>` vs `PaginatedEnvelope<T>`) — never conflate
- **`useState`/`useCookie`** need explicit generics when the initial value is `null` — `useState<User | null>('user', () => null)`, `useCookie<string | null>('auth-token', ...)`
- **Run `pnpm typecheck`** before considering any frontend task done (in addition to `pnpm lint:fix`)

## Design System

The app and the marketing site share one identity. The app is used daily on phones to answer "who owes what?" and to add an expense, so when expressiveness and clarity compete, clarity wins.

### Principles

1. **The background carries the brand.** Bottle-green tinted surfaces, no neutral greys.
2. **A saturated fill means a person.** `person-*` colours only fill an avatar, a share-bar segment or a chart mark that stands for that person, always under `text-ink`. Never use them for text, icons, borders, buttons or decoration. One exception, as on the website: in dark mode the main button and switched-on controls are mint, like person 1.
3. **Meaning is text, never a fill.** Owed, owing, success and error are coloured text with a sign or a word, so they cannot be mistaken for a person.
4. **Tone, not outlines.** Panels are borderless blocks with large radii. Shadows only on floating layers. No card inside a card: use spacing or a hairline.
5. **Figures are the display type.** Gabarito (`font-display`) for headings and standalone amounts, Geist for everything else, including amounts in rows.

### Theme files

- `app/assets/css/main.css`: colour scales, person colours, the `--ui-*` values Nuxt UI reads, and `--sd-*` roles Nuxt UI lacks. Light and dark values are set side by side.
- `app/app.config.ts`: component defaults. Change the look of a Nuxt UI component here, not page by page.
- The page colour is repeated where CSS variables do not reach: `nuxt.config.ts` (theme-color, manifest), `app/app.vue`, `app/spa-loading-template.html`. Change them together.
- Fonts are self-hosted packages. Do not load fonts from another site.

| Role | Class |
|---|---|
| Page, hover, panel, pressed or track | `bg-default`, `bg-muted`, `bg-elevated`, `bg-accented` |
| Floating layer, secondary button on a panel | `bg-raised` |
| Field | `bg-well ring-field` |
| Headings and figures, body, secondary, meta | `text-highlighted`, `text-default`, `text-toned`, `text-muted` |
| Hairline | `border-default`, `divide-default` |
| Links, focus, selected controls | `primary` |
| Main button | `bg-cta text-on-cta` (the default `UButton`) |
| Chart marks that are not people | `bg-chart`, or `markColor` from `useChartTheme` |

`secondary` equals neutral; do not use it. Never use raw palette classes such as `text-green-600` or `border-gray-200`.

### People

- Everyone in a group has a slot number stored on their membership, so their colour does not change when others join or leave. The API returns it as `personSlot`; never work it out from a list of ids.
- `useGroupPeople(groupId)`: call `registerPeople(people)` with everyone the page has loaded, and `personSlot(userId)` where a person is shown. Each call replaces the previous list. In a group with subgroups, register the subgroups' members and the member list together: each can miss someone the other has.
- Slots have no upper limit. `personFill` and `personRing` wrap around after eight colours, so a name or initials always accompany the colour.
- `<UserAvatar :person-slot>` inside a group. Without a slot (header, profile, admin, dashboard, people who left, a missing `personSlot`) it is neutral.
- A subgroup is its people: overlapping member avatars, and a segment made of its members' colours without gaps.
- Helpers: `personFill`, `personRing` (`utils/personColor.ts`).

### Share bar

`<UiShareBar>` shows a total cut into proportional parts. Use it only when the parts add up to a real total and the proportions are the message: a split, who paid. Do not use it for net balances, dashboard totals, every expense row, or decoration. Expense splits use `ExpensesSplitSummary`, which adds the unassigned part, the 100% mark and the message.

### Money

- Only a net balance is coloured (`balanceTone(n)`), with `+` or `−` and words such as "You owe". Amounts paid, shares and totals are `text-highlighted`.
- Row amounts are right-aligned and never truncated; the name truncates.

### Layout and components

- **Mobile first**: design for phones, then add `sm:`/`md:`/`lg:`. Utility classes only, no scoped styles or CSS modules.
- **Page**: `py-6 sm:py-8`, one `h1` through `UiCardHeader`. The side padding comes from the layout. Forms, profile and two-factor setup use `max-w-2xl`, admin home and Add Import `max-w-3xl`, lists and group pages the full width.
- **Signed-out pages**: `AuthPage` (`components/auth/`) provides the logo, `h1`, panel and link below.
- **Panel**: a bare `UCard`. Section heading inside: `h2` with `font-display text-xl font-semibold`; a section heading on the page itself is `text-2xl font-semibold tracking-tight`.
- **List**: one panel with hairline rows (`divide-y divide-default`), not a stack of cards. The whole row is the link where it has one destination.
- **Buttons**: one solid button per view, except that each expense waiting for approval has its own. Labels wrap through the theme, so do not override them per page. On a dialog the secondary button is `outline`, because `soft` has the dialog's own colour. Secondary `color="neutral" variant="soft"`, tertiary `ghost`, destructive `color="error" variant="soft"` and solid only in the confirm dialog. The main action on phones is `size="lg"` and full width. Main controls are at least 40px high.
- **Badges**: neutral. Colour only for a status, always with words.
- **Dialogs**: when a dialog can be tall, put its buttons in the body, so enlarged text cannot squeeze the fields between header and footer.
- **Icons**: Lucide only (`i-lucide-*`).
- **Loading, empty, error**: skeletons in the shape of the final layout, `UiEmptyState` without a box around it, and an error with Retry. A failed load must never look like empty data.
- **Toasts**: `useNotifications` passes `duration: 4000` and `position: 'top-center'`. Errors in a form also stay as text in the form.
- **App messages** (offline, update, install): `PwaMessage`, one at a time.
- **Tables**: only where columns are compared, from `lg` up, with rows below that (`pages/admin/ai/index.vue`). Define columns as a `computed` so labels follow the language.
- **Safe area**: the default layout adds `pb-[env(safe-area-inset-bottom)]`; anything fixed to the bottom does the same.
- **No global FAB**: navigation stays in the `UHeader` drawer.

### Accessibility

- Text needs 4.5:1 in both themes, field borders and focus 3:1. Do not fade text with `opacity-*`; use `text-muted`.
- Everything must work at 390px with 200% text: size columns in `rem`, let buttons and rows wrap, and check in Italian, which is longer.
- Focus is a solid `primary` outline everywhere. When an action removes or disables the focused control, call `restoreLostFocus()`; after a refused form, focus the first field in error (`focusFirstError()` in the split forms).
- Motion only shows a change of state, and stops with reduced motion.

## State

No Pinia. State via: composable-local `ref()` → `readonly()`, singleton refs (outside function), `useState()` (auth user), `useCookie()` (tokens, persistent).

## Non-Obvious Implementation

- Auth restore: `auth.client.ts` plugin calls `/users/me` on app start to restore session
- Proactive token refresh: `auth-refresh.client.ts` schedules a refresh before JWT expiry (`max(exp-60, 10)`s) and on `visibilitychange` (sleep/wake safety net); on failure, `refreshToken()` clears the session and `auth.client.ts` redirects to /
- Two-phase import: `analyzeFile()` → `ImportMappingForm` → `importWithMapping()`. Alias-mode groups force `SplitDuoAlias` type (4) and pass `aliasMappings` (alias name → alias GUID) in the mapping payload.
- **Alias mode**: `group.useAliases` (immutable after creation) switches members page to `AliasMembersList` (alias cards + finalize banner) and `ExpenseForm` to alias-based splits (`aliasSplits` payload). `useAliases` composable wraps the alias CRUD endpoints; `useBalances` enriches balances with alias metadata when `isAliasMode`.
- PWA: `@vite-pwa/nuxt` in `nuxt.config.ts` with manifest, workbox runtime caching, auto-update. `PwaUpdate.vue` prompts users on new deployments.

## Documentation Resources

MCP servers are available for up-to-date Nuxt and Nuxt UI docs:

- **Nuxt**: `mcp__nuxt-remote__*` tools (list pages, get docs, modules, etc.)
- **Nuxt UI**: `mcp__nuxt-ui-remote__*` tools (list/get components, composables, examples, etc.)

## Rules When Modifying This Code

- **Don't add Pinia** — use composable patterns with `ref()`/`readonly()`/`useState()`
- **Don't create custom UI components** when Nuxt UI provides one
- **Extract into components** when a template chunk has clear responsibility or would be repeated — don't leave everything inline in a single large template
- **Don't add scoped styles** — use Tailwind utility classes
- **Match existing patterns** — resource composables return `readonly()` state, catch errors internally, use `useNotifications`
- **Archived groups are read-only** — gate every group write control with `canWrite` from `useGroupAccess(groupId)`, and wrap group write pages in `<GroupsReadOnlyGate :group-id="groupId">`. Load the group through `useGroups`/`useBalances` first: both flags stay false until its status is known.
- **Use `useApi()`** for all API calls — never call `$fetch` directly
- **Use `useModal()`** for confirmation dialogs — don't create ad-hoc modals
- **Run `pnpm lint:fix`** before considering any frontend task done
- **Failure texts** — never show `error.message`: it is technical (method, URL, status). Use `failureMessage(error, refusedText)` from `useFailureMessage`, which has the texts for no connection, too many attempts and server errors; the caller supplies the one for a refused request. Show `backendMessage(error)` only where the backend's text is localized (imports are not). Call a link invalid only when `apiFailure(error)` is `'refused'`. In tests, build errors with `~/tests/apiFailures`.
- **Signed-out pages** — `layout: 'auth'` also means that the page stays open when the session ends (`auth.client.ts`), so it must work without a user.
- **Error handling in event handlers** — resource composables already catch errors and show a toast. Event handlers that call composable methods should use `catch { // Error shown via toast }`, not `console.error` (redundant double-handling). See `NormalMembersList.vue` `confirmRoleChange` as the reference pattern.
- **Name fallbacks in modal copy** — when interpolating a user's name into confirmation modal text, use `user.firstName || user.fullName || ''` to avoid rendering `undefined` when `firstName` is empty. See `NormalMembersList.vue` as the reference pattern.
- **Self-action gating** — prefer `v-if` to hide action controls for the current user's own row/card rather than `:disabled`. Hiding is cleaner (no ghost button) and avoids over-disabling unrelated actions in the same dropdown. See `NormalMembersList.vue` as the reference pattern.
- **User settings** — live in `useState('user-settings')` via `useUserSettings` composable. `auth.client.ts` watches `user` and calls `syncFromUser` to apply the saved theme on any auth state change. Updates go via debounced PUT to `/users/me/settings`. Theme `"auto"` maps to Nuxt UI's `"system"` color-mode preference. `colorMode.storage` is set to `'cookie'` in `nuxt.config.ts` so the server-synced theme wins over stale localStorage on reload.
- **i18n — all user-facing strings via `$t()` / `useI18n()`** — never hardcode English in `.vue` files or composables. Use `$t('key')` in templates, `t('key')` from `useI18n()` in script. Locale files: `i18n/locales/en.json` + `it.json` (flat dotted keys, structurally identical). `@nuxtjs/i18n` v10 with `no_prefix` strategy, `lazy` loading. Nuxt UI v4 locale wired via `<UApp :locale="uiLocale">` in `app.vue` using `@nuxt/ui/locale`. Escape `@` in locale messages with `{'@'}` (ICU MessageFormat). No HTML in translation messages (use template-level tags instead).
- **i18n — names from the API** — category and payment mode names are translated by id (`categories.<id>`, `paymentModes.<id>`) in `useCategories` / `usePaymentModes`. Show names from there, and compare or send ids, never names. A new backend enum value needs a key in both locale files.
- **i18n — language switching** — `useUserSettings` syncs `uiLanguage` ↔ `setLocale()` on auth state change and settings update. `LanguageSwitcher.vue` (in `components/settings/`) calls `setLocale()` + `settings.update()` + `refreshToken()` — the backend re-issues the JWT with the new `lang` claim. `base.ts` sends `Accept-Language` header on every API request matching the active locale. Backend returns a new token in the settings update response when `uiLanguage` changes.
- **Settlements** — confirm flow is a page (`settle/confirm`, query-param prefill), not a modal. Expense cards branch on `expense.expenseTypeId === 1`: compute the display title frontend-side from `paidByUser` + split/alias-split data (no backend field), badge it, and suppress the edit affordance (delete only).
- **ApexCharts labels are HTML sinks** — `tooltip.x.formatter`, `tooltip.y.title.formatter`, `tooltip.y.formatter`, `legend.formatter` / `tooltipHoverFormatter`, and `tooltip.custom` all write HTML. ApexCharts' `nameAsHtml` only escapes when a formatter returns the raw label or raw + `": "`; `tooltip.y.formatter` is written unconditionally. Escape user-derived labels with `escapeHtml` (`app/utils/html.ts`), and keep `xaxis.categories` / `labels` raw because they render as SVG text.