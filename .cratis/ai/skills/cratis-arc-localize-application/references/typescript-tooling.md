<!-- cratis-ai-managed: skills/cratis-arc-localize-application/references/typescript-tooling.md -->
# The `cratis-l10n` tool, translation services and missing packs

## Contents

- Prerequisites
- Layout the tool reads
- Commands
- Run it
- Translation service file masks
- Checks to run
- CI gates for source text and message IDs
- Diagnose a missing pack
- Upgrades

Use the tool by default: generated loaders and accessors keep the wiring and the message types in step with the catalogs. Write the wiring by hand only when the tool cannot run (see Register by hand in `typescript.md`). Paths, tags and names are illustrative.

## Prerequisites

`cratis-l10n` is an npm executable included in `@cratis/arc` (not a `cratis` subcommand). It and the Vite `localization()` plugin from `@cratis/arc.vite` need Node.js 22.15 or later on 22.x, 23.5 or later on 23.x, or 24 and later. The requirement applies to the tooling only, not the browser. Run `node --version` first.

## Layout the tool reads

| File | Purpose |
| --- | --- |
| `localization.json` | `languages`, `default` and optionally `generatedDir`. |
| `Features/<Feature>/<Slice>/messages.en.json` | English beside the slice: flat full IDs to ICU strings. |
| `Shell/messages.en.json` | Shared `app.common.*` English. |
| `locales/<tag>/<feature>.json` | Translations of `app.<feature>.*`. |
| `locales/<tag>/overrides.json` | Sparse override of `arc.*` and `components.*` texts. |
| `locales/en/*.json`, `locales/en/.revision.json` | Exchange templates; only `export` writes them. The application always loads English from the slice files. |
| `generated/` | Generated TypeScript; keep out of version control. |

## Commands

Run from the application root, or add `--root <dir>`.

| Command | Does |
| --- | --- |
| `cratis-l10n build` | Writes `localization-types.ts` (`MessageId`, `MessageParameters`), `messages.ts` (accessors and `m`) and `localization-loaders.ts` (`localizationPolicy`, `catalogLoaders`, `overrideLoaders`, `packLoaders`). |
| `cratis-l10n add <tag>` | Adds a language and seeds missing keys with English; existing translations stay. |
| `cratis-l10n export` | Writes the English templates and their revision. Rerun after changing English or IDs, before sending files out. |
| `cratis-l10n check` | Validates IDs, ICU syntax, placeholder names and types, and coverage. |
| `cratis-l10n check --usage` | Also fails on literal `t('app.…')` calls whose ID the default catalog does not define. |

`check` exits `0` for success (warnings included), `1` for validation errors and `2` for usage or I/O errors. Missing entries in partial catalogs and stale template revisions are warnings.

## Run it

With Vite, register `localization()` from `@cratis/arc.vite` in `vite.config.ts`: it generates before a build and regenerates as you edit catalogs, translations or the policy in dev. Without Vite, use `"prebuild": "cratis-l10n build"` and `"check:l10n": "cratis-l10n check"` in `package.json`, and run `check:l10n` in CI. Use a bundler that supports literal dynamic JSON imports and enable `resolveJsonModule`.

## Translation service file masks

The service exchanges the files `export` writes. Use these masks in the service's own syntax (placeholder names differ per service, so take them from its documentation):

- Source: `locales/en/*.json`. Exclude `locales/en/.revision.json`.
- Translation: the same file name under `locales/<tag>/`, so `locales/en/hours.json` becomes `locales/nb/hours.json`.
- Use canonical tags for the directory (`pt-BR`, not `pt_br`), which may need the service's language-code mapping.
- Keep the placeholder names and their compatible types as in English; `check` fails on a renamed placeholder. Write the plural branches the target language needs, since its categories differ from English.
- Do not send `overrides.json` unless you want translators to own platform wording.

After import: run `cratis-l10n check`, then `cratis-l10n build`. If English changed since the export, rerun `export` and resend; a stale revision is only a warning, so treat it as a blocker for release yourself.

## Checks to run

1. `cratis-l10n check` (exit code, warnings read).
2. The project's type check and build: the generated accessors check arguments and `m` member names. `t` itself accepts any string, so a typo in a literal ID is not a compile error.
3. The switch checks in `typescript-switcher.md` for one language.
4. On the backend, the culture-selection checks in `csharp.md` or `go.md`.

## CI gates for source text and message IDs

Opt in to both checks for localized files: ESLint catches hard-coded UI text and `cratis-l10n check --usage` catches missing literal IDs. Neither replaces the project type check or a render spec.

1. Install `@cratis/eslint-plugin-arc` as a dev dependency. Add this flat-config entry after the project's parser configuration, and include those files in the CI lint command:

   ```javascript
   import arc from '@cratis/eslint-plugin-arc';

   export default [
       // Existing project config goes first.
       {
           files: ['Features/**/*.tsx'],
           plugins: { '@cratis/arc': arc },
           rules: { '@cratis/arc/no-untranslated-literal': 'error' },
       },
   ];
   ```

   The rule flags text with letters in JSX children or in `label`, `title`, `placeholder`, `aria-label`, `alt` or `header`, including literal parts of template strings. Calls, numbers and ordinary test IDs are not flagged. Use `additionalProps` to add label props, `props` to replace the defaults, or `allow` for exact text or `/regex/` exceptions. For a deliberate one-off, use `// eslint-disable-next-line @cratis/arc/no-untranslated-literal` (inside a JSX child list, use a JSX comment).
2. Run `cratis-l10n check --usage` in CI, for example as the `check:l10n` script. It reports the file, line and missing ID and exits `1` on a missing literal `app.*` ID, including in a `locale.t(...)` call. It does not resolve dynamically supplied IDs. Use the generated accessors for messages known at authoring time.
3. To start with only the localized files, set the following `usage` property in `localization.json` (excerpt). With no `include`, the scan covers project source files; `exclude` removes matches. `unused` is off by default; set it to `"warn"` to report unused IDs without failing, or `"error"` to fail. Literal app IDs and calls to accessors imported from the generated `messages` module count as uses. IDs assembled only at runtime do not.

   ```json
   {
       "usage": {
           "include": ["Features/**/*.tsx"],
           "exclude": ["**/*.spec.tsx"],
           "unused": "warn"
       }
   }
   ```

## Diagnose a missing pack

A pack is optional and never downloaded, so a missing one is not an error: the language falls back to English.

1. Check that the package is installed: `npm ls @cratis/arc.locale.nb @cratis/components.locale.nb`.
2. The generator adds a pack to `packLoaders` only when it is installed, listed in the application's `dependencies`, named `@cratis/arc.locale.<tag>` or `@cratis/components.locale.<tag>`, and the tag is a configured language or its parent. Check each.
3. `build` reports a missing pack as an English fallback. Read its warnings.
4. Use `packLoaders.arc` in the Arc registry and `packLoaders.components` in the Components registry. For Bokmål widget text install `@cratis/components.locale.nb` at the same version as `@cratis/components`, so the installed Components version is in the pack's `coreRange`. Run `build` and `check`: `check` accepts a Components pack without a `sourceTemplateRevision`. Never edit the pack to silence an error.
5. An Arc pack is refused, with an error reported, when it is malformed, when its manifest locale is invalid, or when its same-minor range excludes your installed `@cratis/arc`. A different English template revision only warns and the pack still loads. Pass `onDiagnostic` to read the reports, and upgrade the pack and the library together.
   - The only accepted Arc pack range is one minor line, written `>=x.y.0 <x.(y+1).0`. A wider or differently written range is refused exactly like a wrong one, so never edit or widen `coreRange` to make a pack load.
   - After an upgrade that leaves the pack behind: install the pack released for the new minor line, or stay on the previous minor until it exists. Until then put the platform IDs you need (`arc.*`, `components.*`) in `locales/<tag>/overrides.json`; an application file beats a pack for the same ID and needs no range.
   - There is no option that loads an incompatible pack and no per-pack fallback callback; `onDiagnostic` only reports.
6. The pack tag must match a language in `localization.json` or one of its parent tags. For example, an `nb` pack can serve configured `nb-NO`; an unrelated pack is not loaded.
7. If the pack cannot be installed, put the texts you need in `locales/<tag>/overrides.json`.

## Upgrades

After upgrading `@cratis/arc` or `@cratis/components`, run `cratis-l10n build` and `check`: new platform texts are English until the pack or your overrides cover them. A changed English text or ID needs a new `export` before translators work again.
