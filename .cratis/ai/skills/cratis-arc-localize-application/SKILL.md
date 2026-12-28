---
name: cratis-arc-localize-application
description: Use when an Arc application with a React frontend must show screens, refusals and widget text in more than one language, add a language, add a language switcher, hand translation files to a translation service, test localized behavior, catch hard-coded JSX text or missing message IDs in CI, or find out why a language shows English or another visitor's language (a refused or missing catalog pack after a package upgrade, server-rendered pages, validation messages the server should word). Not for the backend culture settings alone (use cratis-arc-host-application), a single-language literal-tree setup (use cratis-arc-react-bind-slice), restyling Components (use cratis-components-theme-application) or version pairing and upgrade order (use cratis-platform-upgrade-application).
compatibility: Needs an Arc backend and an Arc React frontend. The `cratis-l10n` localization tooling needs a Node.js version its package supports.
---
<!-- cratis-ai-managed: skills/cratis-arc-localize-application/SKILL.md -->

# Localize an Arc application

One shared policy, English beside each slice, one locale root. Three facts decide the rest:

- **English is the only built-in language.** Every other language is an opt-in catalog: files the application owns, or an optional pack such as `@cratis/arc.locale.nb`. Packs are never downloaded; a missing one falls back to English.
- **The nearest Arc locale decides the language.** Read it from the `<Arc locale>` root (or the request on the server). Never pick it from the browser or a message's wording.
- **Language and regional format are independently configurable.** The format locale defaults to the UI language, so switching languages can change date and number formatting. Set `formatLocale` explicitly to preserve regional formatting across a language switch.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `go.mod` → go). The React frontend is always in `typescript.md`, plus `typescript-switcher.md` and `typescript-tooling.md`. Kotlin/Java (the Spring Boot `ArcLocalization` bean) and Elixir (the `localization:` application option) negotiate the UI language and serve server catalogs; follow their SDK documentation for the backend side. Arc for Python has no localization: do the frontend steps and expect English server text.

## Default path

1. **Declare the languages once.** Put the supported languages and the default in `localization.json` at the application root, and enable localization on the backend with the same list. See [language policy](references/policy.md). Done when a supported `Accept-Language` returns a matching `Content-Language` and `cratis-l10n check --server path/to/appsettings.json` passes.
2. **Write English beside each slice** in `messages.en.json`: flat full message IDs mapped to ICU MessageFormat strings. Run `cratis-l10n build` (Vite: the `localization()` plugin) so the generated accessors and loaders exist, and show text with the generated accessor `m.<feature>.<name>(values)`, and with `t(id, values)` only for an ID known at runtime; never with a literal. To word a message, use `cratis-arc-write-localized-text`. For authored validation use `WithArcMessage`; map a descriptor only to supply client copy for a refusal without its own ID (`references/typescript.md`). Done when no component renders a literal sentence or server `message`.
3. **Mount once.** Create one locale store with one catalog registry, pass it to `<Arc locale>` at the root and register every feature the root can show; loaders are lazy per language, not per route. Done when the network panel requests no language outside the selected one, its parents, the default and English.
4. **Add a language.** Add one translated file per feature. For Bokmål widget text install `@cratis/components.locale.nb` at the same version as `@cratis/components` and register the generated pack loaders with the Components provider. Use sparse overrides only to supply or reword individual platform messages. Omit untranslated keys so they fall back to English. Done when `cratis-l10n check` passes and the screen shows the language.
5. **Add the switcher and verify on an open route.** Never reload to switch. Done when the switch checks pass, including a late refusal and an unsaved draft.
6. **Server-rendered pages only:** create one locale store per request from the request's headers and hydrate the browser store from its snapshot. Never share one store between requests. See Server rendering in `typescript.md`.
7. **Translation services and missing packs:** hand translation files to a translation service and diagnose a missing pack with the `cratis-l10n` tool (`references/typescript-tooling.md`). Write the wiring by hand only when the tool cannot run (an explicit exception); then read text with `t(id, values)` and register catalogs as in Register by hand in `typescript.md`.

## Rules

- **Match descriptors, never prose.** Server text can be reworded or translated. Show framework and mapped refusals from the descriptor; show unmapped authored text as written.
- **Widget text and accessible names stay configurable.** Supply Components' labels and accessible names through `catalogRegistry` (or an explicit `value.catalog`) or `value.messages`, and name custom controls from the catalog, so assistive technology matches the screen.
- **Localize user-facing text only.** Tool names and descriptions, agent prompts and resource text for a model stay English; see the `localized-text` rule (application profile).
- **Tag foreign text.** Text in another language than the UI carries its own `lang`.
- **Never keep a user's language in process-wide server state**; requests would share it.
- **Never write `Accept-Language` yourself.** The root sends it; a hand-written header replaces it.

## Catalog

| Piece | Use it when |
| --- | --- |
| Shared `localization.json` | Backend and frontend must agree on languages and default; `references/policy.md`. |
| `messages.en.json` per slice | Texts belong to one feature; English is the source. |
| `locales/<tag>/<area>.json` | A language translates one feature's texts. |
| `locales/<tag>/overrides.json` | Reword a few platform (`arc.*`, `components.*`) texts. |
| Optional pack | A maintained translation of platform text exists for the language. |
| `catalogRegistry` on Components | Components-owned labels must follow the UI language. |
| Format locale | Dates and numbers follow a regional convention other than the UI language. |
| `LanguageSelector` | The user picks the language; use your own control only when it cannot fit. |
| `cratis-l10n build`, `add`, `export`, `check` | Generate loaders and types, add a language, write exchange files, validate. |
| `cratis-l10n check --usage` | Fail CI on literal `t('app.…')` IDs missing from the default catalog; scope the scan and optionally report unused IDs. See CI gates in `typescript-tooling.md`. |
| Opt-in `@cratis/arc/no-untranslated-literal` | Fail lint when JSX contains hard-coded user-facing text. See CI gates in `typescript-tooling.md`. |
| Locale test helpers | Set both cultures for a test flow, send a request language to a test host, render with independent UI and format locales, or set the browser locale for a Playwright group. See Specs in `csharp.md` and `typescript.md`. |

## Related skills

Nearest skill: `cratis-arc-react-bind-slice` (single-language literal trees). Backend culture options: `cratis-arc-host-application`. Forms: `cratis-components-submit-form`. Provider, `useFormatting`, `ArcComponentsProvider` and `LanguageSelector`: `cratis-components-theme-application`. Wording messages, IDs and plurals: `cratis-arc-write-localized-text`. Accessibility: `cratis-components-accessibility`.
