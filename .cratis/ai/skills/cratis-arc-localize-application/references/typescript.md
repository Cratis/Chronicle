<!-- cratis-ai-managed: skills/cratis-arc-localize-application/references/typescript.md -->
# Localize an Arc React frontend

## Contents

- Prerequisites
- Step 1: declare the languages
- Step 2: write English and use it
- Step 3: mount once
- Step 4: add a language
- Components text
- Regional format
- Register by hand
- Server rendering
- Server-worded validation messages
- Specs
- Related references

## Prerequisites

`@cratis/arc` and `@cratis/arc.react` in the project, and `resolveJsonModule` enabled in `tsconfig.json` because the catalogs are imported as JSON. Language tags, IDs and names below are illustrative, and the same tags (`en`, `nb`) are used in `csharp.md` and `go.md`. The backend side is in `csharp.md` or `go.md`. A Node server (`@cratis/arc.core`) opts in with `ArcApplication.createBuilder({ localization: { languages, default } })`, adds server catalogs with `.addCatalog({ en: { ... } })`, reads `uiLanguage()` in an operation and renders for a recipient with `withUiLanguage(tag, () => app.message(id))`; the switcher and its checks are in `typescript-switcher.md`; the optional tool and translation-service handoff are in `typescript-tooling.md`.

## Step 1: declare the languages

```json
{
    "languages": ["en", "nb"],
    "default": "en"
}
```

Save it as `localization.json` in the frontend root. Use canonical tags and include the default. The backend list must name the same languages, or the server will answer in a language the client cannot show. Done when the file parses and `cratis-l10n check --server path/to/appsettings.json` passes. Aliases, the backend side and the `no` → `nb` alias are in `policy.md`.

## Step 2: write English and use it

Write each slice's texts next to it, as `messages.en.json` with flat, full IDs `app.<feature>.<name>` mapped to ICU MessageFormat strings with named placeholders. For the wording itself (IDs, plurals, selects, markup, translator context) use `cratis-arc-write-localized-text`.

```json
{
    "app.hours.title": "Hours",
    "app.hours.saved": "Saved {count, plural, one {# entry} other {# entries}}."
}
```

Read texts with the generated accessors: `m.<feature>.<name>(values)` from `generated/messages.ts` returns the text for the active language, with the argument types of the message checked at compile time. Use `t(id, values)` only for an ID that is known at runtime. Accessors format through `Globals.locale`, so set `Globals.locale = locale` once at browser start-up (Step 3). Call `useLocale()` in the component so it renders again when the language changes; an accessor alone does not subscribe. When no catalog can render the message, an accessor returns the message ID.

```tsx
import { useLocale } from '@cratis/arc.react';
import { m } from './generated/messages';

export function Title() {
    useLocale();
    return <h1>{m.hours.title()}</h1>;
}
```

For `t`, read it in a component with `useLocale()`, and in a view model from the injected `LocaleService` (from `@cratis/arc/localization`):

```tsx
import { useLocale } from '@cratis/arc.react';

export function Title() {
    const t = useLocale()?.t;
    return <h1>{t?.('app.hours.title')}</h1>;
}
```

`t` is `undefined` when the root has no locale and returns `undefined` for an unknown ID, so keep the optional chaining. Done when the screen renders `Hours` through the accessor.

For authored validation, use `WithArcMessage`: the formatter tries its ID for authored rules, not for recognized framework rules. Map a descriptor only when supplying client copy for a refusal without its own ID, by `<reason>/<reasonDetail>` exactly as it arrives on the result. When the server owns the wording (a server-worded `.resx` message), the formatter displays the server text as written.

```tsx
<CommandForm command={RegisterHours} validationDescriptors={{ 'constraintViolation/UniqueHours': 'app.hours.duplicate' }} />
```

Set the same mapping on `CommandFormDefaults` to cover every form. For a dialog or toast, keep the command result in state and render `CommandFeedback` from `@cratis/arc.react/commands` with the same mapping; for custom rendering call `useCommandFeedbackFormatter(descriptors)`. Never render `result.message` directly: it is server text in the server's language. Known framework failures are translated without a mapping; an unmapped authored message shows as written. A public exception failure (`PublicFailureFeedback`) is rendered by `formatMappedFailureFeedback(locale, result)`, not by the descriptor map; keep the surface's generic failure text for when it returns `undefined`.

## Step 3: mount once

Create one locale store at module level and pass it to the single `<Arc>` root. Render after `ready` resolves, because `t` has no catalog until the first load finishes. The store's registry holds everything `useLocale().t` translates, and its loaders are lazy per language, not per route: register every feature map the root can show (here `catalogLoaders.hours` and the shared `catalogLoaders.common`). To keep a route's catalog out of the root, give it its own `createCatalogRegistry` and `await registry.load(tag)`; that translator is not bound to `useLocale().t` and you call it yourself.

```tsx
import { createCatalogRegistry } from '@cratis/arc/localization/catalog';
import { createLocale } from '@cratis/arc/localization';
import { Arc } from '@cratis/arc.react';
import { createRoot } from 'react-dom/client';
import { Globals } from '@cratis/arc';
import { catalogLoaders, localizationPolicy, overrideLoaders, packLoaders } from './generated/localization-loaders';

const registry = createCatalogRegistry({
    default: localizationPolicy.defaultLocale,
    catalog: [packLoaders.arc, overrideLoaders, catalogLoaders.common, catalogLoaders.hours],
});
export const locale = createLocale({
    ...localizationPolicy,
    catalogRegistry: registry,
    storageKey: 'ui-language',
});
Globals.locale = locale;

const root = createRoot(document.getElementById('root')!);
void locale.ready.then(() => root.render(<Arc locale={locale}><App /></Arc>));
```

The `generated/` files come from the tool (keep that directory out of version control) and `localizationPolicy` replaces any hand-kept list of languages; without the tool, see Register by hand. Each language loader runs only when that language is requested, so a French file is not fetched for an English user. `storageKey` remembers the user's choice. Add `detectBrowserLanguage: true` only to start from the browser's language, and `initialLocale` for a language stored in the user's profile. Done when `locale.getSnapshot().locale` is the expected tag and the network panel shows no request for a language outside the selected one, its parents, the default and English.

## Step 4: add a language

1. Add the tag to `localization.json` and to the backend list.
2. Add `locales/<tag>/<feature>.json` per feature; the second segment of the ID names the file (`app.hours.*` → `hours.json`; use canonical tags for directories, such as `pt-BR`). `cratis-l10n add <tag>` creates them with English filled in; for a partial translation, delete the keys you have not translated so the runtime falls back (the tag, its parent `nb-NO` → `nb`, then English).
3. Optionally reword platform text in `locales/<tag>/overrides.json` using `arc.*` and `components.*` IDs. An application file beats a pack for the same ID. Write this file by hand: `cratis-l10n add` and a model renderer create only feature files and never recreate it, so keep it in version control. `overrides` is reserved, so never name a feature `overrides` (an `app.overrides.*` ID is refused).
4. For Norwegian Bokmål platform text, install `@cratis/arc.locale.nb` for Arc and `@cratis/components.locale.nb` at the same version as `@cratis/components` for widgets. Run `cratis-l10n build` and `cratis-l10n check`. Packs are optional: without one that language shows English platform text unless you override it. For Bokmål write `nb` (or `nb-NO`), never `no`: the packs are Bokmål, and `cratis-l10n add nb` also adds the alias `no` → `nb` so a visitor asking for `no` still gets Bokmål.

Done when `await locale.setLanguage('nb')` returns `true`, the screen shows the translated text and an untranslated key shows English. A `false` result means the tag is unsupported or its catalog failed to load.

## Components text

Mount `ArcComponentsProvider` from `@cratis/components/Localization` inside `<Arc>` in place of `CratisComponentsProvider`; never mount both. It follows Arc's UI language and format locale. Give it one stable `catalogRegistry` and it loads the Components catalog for the current language itself, including after a language switch:

```tsx
const components = createCatalogRegistry({
    default: 'en',
    catalog: [packLoaders.components, overrideLoaders],
});

function Shell({ children }: { children: React.ReactNode }) {
    return <ArcComponentsProvider catalogRegistry={components} toaster>{children}</ArcComponentsProvider>;
}
```

Create the registry once at module level, never inside a render. During a switch, or when a load fails, the last loaded catalog stays in use, so labels never blank. An explicit `value.catalog` wins over the registry and stops the automatic loads.

`packLoaders.components` supplies the maintained Components translations. Keep `overrideLoaders` after the pack so an application override wins for the same `components.*` ID. `ComponentsCatalog` and `ComponentsCatalogRegistry` are exported from `@cratis/components/Localization`. Components' labels, including accessible names and overlay content, come from the catalog; English fills the gaps. Reword one label with `value.messages` (for example `messages: { paginator: { page: n => `Side ${n}` } }`); function-valued keys stay functions. Keep `value` stable. Without Arc's locale, put the language on `CratisComponentsProvider` (`value.locale`, `value.catalog`) and own the language state yourself. See `cratis-components-theme-application` for the label groups.

## Regional format

`createLocale({ formatLocale: 'nb-NO' })` pins date and number formatting. Without it, formatting follows the UI language. On the provider, `value.formatLocale` overrides only the format. Use it when users expect a regional convention that differs from the UI language, for example English text with day-month dates. Never derive a format from the UI language yourself. Done when changing the UI language leaves a pinned date format unchanged.

## Register by hand

Use this only when `cratis-l10n` cannot run. Write the generated shape yourself: dynamic imports of JSON, one loader per tag, and read text with `t(id, values)`; the generated accessors and `localizationPolicy` do not exist then.

```tsx
const registry = createCatalogRegistry({
    default: 'en',
    catalog: [
        { 'app.hours.title': 'Hours' },
        { nb: () => import('./locales/nb/hours.json') },
        { nb: async () => {
            const { default: messages, manifest } = await import('@cratis/arc.locale.nb');
            return { messages, manifest };
        } },
    ],
});
```

A bare dictionary is the application's English. A tag map holds loaders; a pack loader returns `{ messages, manifest }`, and Arc refuses a pack whose manifest range does not include its core version (it reports it and continues in English). Register a Components pack (`@cratis/components.locale.<tag>`) with its messages only, `() => import('@cratis/components.locale.nb').then(m => m.default)`, as the generated loader does: its manifest is not an Arc pack manifest, so Arc refuses it at runtime, and `cratis-l10n build`/`check` check Components compatibility instead. The `products` check in `createCatalogRegistry({ products: { ... } })` applies to other products' packs whose manifest uses the `>=x.y.0 <x.(y+1).0` form: outside that range a pack is refused; without an entry Arc warns and still loads it. Pass `onDiagnostic` to receive those reports instead of the console. Your bundler must support literal dynamic JSON imports.

## Server rendering

Default: create one locale store per request and create the browser store from the server's snapshot. Keep the module-level store of Step 3 for a browser-only application.

```ts
const options = { ...localizationPolicy, catalogRegistry: registry, cookie: true };

// Server, once per request, before rendering <Arc locale={serverLocale}>.
const serverLocale = createLocale({ ...options, request: { cookieHeader, acceptLanguage } });
await serverLocale.ready;
const snapshot = JSON.stringify(serverLocale.getServerSnapshot());

// Browser, before hydrating <Arc locale={clientLocale}>.
const clientLocale = createLocale({ ...options, hydration: JSON.parse(snapshot) });
await clientLocale.ready;
```

- **`request`** takes the request's raw `Cookie` and `Accept-Language` header values. With `cookie: true` the ASP.NET Core culture cookie is tried first, then `Accept-Language`; `initialLocale` (a signed-in profile's language) beats both. A switch in the browser writes the cookie, so the next request renders the chosen language.
- **`hydration`** makes the browser's first render match the server's markup. Afterwards a supported application or saved choice takes over. Move the snapshot with the framework's safe hydration-data mechanism, and use the same languages and catalogs on both sides.
- **Why one store per request.** A server render reads the store's server snapshot. It is fixed to the language the store was created with; `setLocale()` and `setLanguage()` never change it. A module-level store therefore renders its creation-time language for every visitor, and switching it per request only moves the one shared current language, which other visitors' in-flight requests then send to the backend.
- **Request-owned queries and commands** created outside the root: bind the request's store with `instance.setRequestDefaults({ locale: serverLocale })`.
- Send a page that varies by the cookie with `Cache-Control: no-store, private` and a matching `Vary`.
- Avoid a module-level store on a server, switching a shared store per request, and `Globals.locale` on a server. The generated accessors read `Globals.locale`, so on a server render every text, fixed IDs included, with the request's own `useLocale()?.t`.

Done when two requests with different languages, rendered at the same time, each return markup and backend text in their own language, and the browser hydrates without a mismatch warning.

## Server-worded validation messages

A rule message the server translates reaches the screen only when the rule runs on the server. Generated proxies carry a copy of each projectable rule; a blocking copy stops the request in the browser and shows the wording fixed at build time. In a C# backend project set `<CratisProxiesClientValidation>server</CratisProxiesClientValidation>` (a direct generator call takes `--client-validation=server`; the default is `mirrored`), remove the application's own imports of the generated validator classes, then rebuild so the proxies are regenerated. Required-property and route checks still run in the browser. Never translate by matching the English text.

## Specs

In a Vitest DOM spec with `@testing-library/react`, await `renderWithLocale` from `@cratis/arc.react/testing`. Each render gets its own Arc locale store and waits for the initial catalog. Supply the UI `locale`, an inline ICU `catalog` when the component needs translated messages, and a `formatLocale` only when testing a different regional format (it otherwise follows `locale`). For example, `Balance` formats the number using Arc's format locale and passes the formatted string to the message:

```tsx
import { renderWithLocale } from '@cratis/arc.react/testing';
import { expect, it } from 'vitest';
import { Balance } from './Balance';

it('renders Bokmål text with US number formatting', async () => {
    const view = await renderWithLocale(<Balance amount={1.5} />, {
        locale: 'nb',
        formatLocale: 'en-US',
        catalog: { 'app.account.balance': 'Saldo: {amount}' },
    });

    expect(view.queryByText('Saldo: 1.5')).not.toBeNull();
});
```

In Playwright, use the fixture when testing the browser's initial locale, not to bypass the app's switcher. Pass it to `test.use` in a file or describe group:

```typescript
import { test } from '@playwright/test';
import { playwrightLocaleFixture } from '@cratis/arc.react/testing/playwright';

test.use(playwrightLocaleFixture('nb-NO'));
```

Assert the text users see. To test a request preference different from the browser locale, pass it as the second argument: `playwrightLocaleFixture('nb-NO', 'nb, en;q=0.5')`. It overrides `Accept-Language` for the group without dropping other request headers.

## Related references

Open `typescript-switcher.md` for the switcher and checks, and `typescript-tooling.md` for `cratis-l10n`, CI gates, translation-service file masks and a missing pack.
