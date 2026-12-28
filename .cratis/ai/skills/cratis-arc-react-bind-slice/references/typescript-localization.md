<!-- cratis-ai-managed: skills/cratis-arc-react-bind-slice/references/typescript-localization.md -->
# UI language in Arc React

## Contents

- Default path
- What Arc does with the language
- Validation text
- Outside React
- Server rendering (pointer)
- Avoid

For several languages, multi-file catalogs, optional packs, a language switcher or the `cratis-l10n` tool, use `cratis-arc-localize-application` (where installed); this page keeps the literal-tree path (`defineTranslations`).

This is the home for the client side of the UI language: the texts of the application's own screens and the language Arc sends to the backend. Texts and formats of Cratis Components controls follow it through `ArcComponentsProvider`; see `cratis-components-theme-application` (where installed) (`references/localization.md`). The backend decides which cultures it honours; see Request localization in `cratis-arc-host-application` (where installed). Language tags, text keys and the storage key below are illustrative.

## Default path

1. **Define the texts** in one catalogue. The first pack is the fallback and defines the shape; every other pack provides the same keys and value kinds.
2. **Create one locale store** at module level, outside every component.
3. **Pass the store to the Arc host.** Providers that need the language go inside `<Arc>`.
4. **Read texts** with `useTranslation(catalogue)` and **switch** with `useLocale()`.

```tsx
import { createLocale, defineTranslations } from '@cratis/arc/localization';
import { Arc, useLocale, useTranslation } from '@cratis/arc.react';

const translations = defineTranslations('en', { name: 'Name' }, {
    nb: { name: 'Navn' },
});
const locale = createLocale({ catalogue: translations, storageKey: 'ui-language' });

function Profile() {
    const selection = useLocale();
    const text = useTranslation(translations);
    return (
        <>
            <select aria-label="Language" value={selection?.locale} onChange={event => selection?.setLocale(event.target.value)}>
                <option value="en" lang="en">English</option>
                <option value="nb" lang="nb">Norsk bokmål</option>
            </select>
            <label>{text.name}<input name="name" /></label>
        </>
    );
}

export const App = () => <Arc locale={locale}><Profile /></Arc>;
```

- **Lookup:** a text is taken from the pack for the exact tag, then its parent (`nb-NO` → `nb`), then the fallback pack.
- **Supported languages** are the catalogue's packs unless `supported` lists them. Without a catalogue the store defaults to `en`.
- **Initial language:** a valid saved choice wins, then the browser language when `detectBrowserLanguage: true` is set (off by default), then `defaultLocale`.
- **`storageKey`** remembers the choice and follows a change made in another tab. Leave it out for a language that lasts only for the page.
- **`formatLocale`** follows the UI language; set it only to pin `Intl` formatting to another tag.
- **`useLocale()`** returns `locale`, `supported`, `formatLocale` and `setLocale(tag)`. `setLocale` accepts a supported tag. When the host has no `locale`, `useLocale()` returns `undefined` and `useTranslation` returns the fallback pack, so keep the optional chaining.
- `<Arc locale>` also accepts the options object directly. Keep the store or options reference stable across renders.

For a ready-made selector and Components controls in the same language, mount `ArcComponentsProvider` inside `<Arc locale={locale}>` instead of `CratisComponentsProvider`, as described in `cratis-components-theme-application` (where installed).

## What Arc does with the language

- **Requests.** Commands, query requests, polling and the server-sent-events hub's subscribe and unsubscribe requests send the active language as `Accept-Language`. Do not add the header yourself.
- **Live streams.** A WebSocket or server-sent-events stream cannot carry the header. When the host has a locale, Arc puts one language tag in the stream URL instead: the value the `Accept-Language` header would have had, when that is a single valid tag. The backend uses it only when it has localization configured and supports that culture.
- **Switching.** A change refreshes query results and reopens live subscriptions. Nothing is remounted, so inputs and component state keep their values.
- **Document.** The localized host sets `<html lang>`. Use one localized `<Arc>` per page.

## Validation text

- With a locale on the host, `CommandForm` shows Arc-owned failures (such as a missing required field) in English or Norwegian Bokmål. A message authored in a rule with a message ID or descriptor is resolved through the active catalog first. If the catalog cannot resolve it, the form uses the `validationDescriptors` mapping or built-in copy where one applies, and otherwise the original message; a rule without an ID passes through unchanged. Without a locale the original messages are shown.
- To change the wording, supply `formatValidationResult` on the form or in `CommandFormDefaults`. Decide by `reason` and `reasonDetail`, never by message text. In a custom React display (a dialog, toast or `errorDisplayComponent`), use `useCommandFeedbackFormatter(validationDescriptors)` from `@cratis/arc.react/commands`, not `result.message`: it follows the active locale and returns the text and an optional language tag. Outside React, for your own display, `createValidationFormatter(await registry.load(locale)).formatValidationResult(result, { fieldTitle, fieldName })` from `@cratis/arc/localization/catalog` (the standalone `formatValidationResult` is deprecated) returns the platform text for those failures and the original message for every other.
- **Rule messages translated by the server.** For translated rule messages to reach the UI, run those rules on the server. See "Server-worded validation messages" in the `cratis-arc-localize-application` (where installed) skill's `references/typescript.md` for the proxy setup.

## Outside React

- A command or query instance used without the host: `instance.setRequestDefaults({ locale })`. The call replaces the process-wide defaults for that instance, so include `httpHeadersCallback` when the application has one.
- A browser application without React: set `Globals.locale = locale` (from `@cratis/arc`) once at startup.
- A query or command instance that belongs to one server request: bind that request's store with `instance.setRequestDefaults({ locale })`.

## Server rendering

One locale store per request, and the browser store created from what the server rendered: see "Server rendering" in `cratis-arc-localize-application` (where installed) (`references/typescript.md`).

## Avoid

- Returning `Accept-Language` from `httpHeadersCallback`: an explicit header replaces the automatic one, and a live stream gets it only when it is a single valid language tag. A preference list (`nb, en;q=0.8`) is dropped, so the stream has no language.
- Creating the store or the options object inside a component.
- A second localized `<Arc>` on the same page: a document has one language.
- Matching on message text to translate a validation failure.
