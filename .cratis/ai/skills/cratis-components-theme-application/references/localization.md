<!-- cratis-ai-managed: skills/cratis-components-theme-application/references/localization.md -->
# Language and regional format in Cratis Components

## Contents

- What each setting controls
- Default path
- Supply a catalog
- Override a label
- Message groups
- Language switcher
- Format values
- Avoid

This is the home for the language of Components-owned labels and for the date and number formats of Components controls. The application's own screen texts and the language sent to the backend belong to Arc; see `cratis-arc-react-bind-slice` (`references/typescript-localization.md`). Cratis Components is React-only, so the examples are TypeScript whatever SDK the backend uses. Language tags and names in examples are illustrative.

## What each setting controls

| Setting | Controls | Does not control |
| --- | --- | --- |
| `value.locale` | The UI language: the texts and announcements the underlying React Aria controls supply themselves, and the calendar popover. Default `en-US`. | Components-owned labels: they come from `value.catalog`. The format, when `formatLocale` is set. |
| `value.formatLocale` | The regional format of the date field, the number field and `useFormatting`. Omit it to follow `locale`. | The label language. Changing it never changes a label. |
| `value.catalog` | The translator for Components-owned labels and feedback, including their accessible names and overlay text. Missing messages use English. | Application text, data and server validation messages. |
| `value.messages` | Single labels the product words differently. | Formats. |

All tags are BCP 47. An invalid `locale` falls back to `en-US` for the UI language; a valid `formatLocale` still sets the format. An invalid `formatLocale` is ignored, and the format follows `locale`.

## Default path

1. **The app uses Arc's locale (default).** Mount `ArcComponentsProvider` from `@cratis/components/Localization` inside `<Arc>`, in place of `CratisComponentsProvider`. It follows Arc's UI language and Arc's format locale separately and takes every `CratisComponentsProvider` prop except `messagePacks`.
2. **Configure the languages in Arc**, not here: see `cratis-arc-localize-application`.
3. **Pass one stable `catalogRegistry`**; the provider loads the catalog for the current UI language (see Supply a catalog below).
4. **Add `LanguageSelector`** where the user switches language.

```tsx
import { Arc } from '@cratis/arc.react';
import { ArcComponentsProvider, LanguageSelector } from '@cratis/components/Localization';
import { components, locale } from './locale'; // the Arc locale store and one stable Components catalog registry

export const App = () => (
    <Arc locale={locale}>
        <ArcComponentsProvider catalogRegistry={components} toaster>
            <LanguageSelector />
            {/* routes */}
        </ArcComponentsProvider>
    </Arc>
);
```

- Set `value.locale` or `value.formatLocale` on `ArcComponentsProvider` only to override that one setting; the other still follows Arc.
- `ArcComponentsProvider` is the application's Components provider. Never mount a `CratisComponentsProvider` next to it or around it.
- When `<Arc>` has no locale configured, `ArcComponentsProvider` behaves like a standalone provider: `en-US`, and English labels unless a registry or catalog is supplied.

**Without Arc's locale:** mount `CratisComponentsProvider` with `value.locale` and `value.catalog`. The application owns the language state.

```tsx
<CratisComponentsProvider value={{ locale: 'nb-NO', catalog }}>
    {/* routes */}
</CratisComponentsProvider>
```

## Supply a catalog

`value.catalog` is a translator: `t(id, values?)` returns the formatted string, or `undefined` for a missing message so the label stays English. Use the translator returned by `registry.load(tag)` from `createCatalogRegistry` in `@cratis/arc/localization/catalog`, or any object with the same interface. The catalog holds flat ICU MessageFormat 1 messages with `components.*` IDs.

```tsx
import { createCatalogRegistry } from '@cratis/arc/localization/catalog';

const registry = createCatalogRegistry({
    default: 'en',
    catalog: [{ fr: () => ({ 'components.dialog.cancel': 'Annuler' }) }],
});
const catalog = await registry.load('fr-FR');
```

- English is built in. A catalog may be partial.
- With Arc, pass the registry as `catalogRegistry` on `ArcComponentsProvider` (a `ComponentsCatalogRegistry`, exported from `@cratis/components/Localization`: any object with `load(tag): Promise<ComponentsCatalog>`, such as the `createCatalogRegistry` result above). Create it once and keep the reference stable. The provider loads the catalog for the current UI language, and loads again when it changes. While a language loads, or when a load fails, the last loaded catalog stays in use. An explicit `value.catalog` takes precedence and stops the automatic loads.
- Without Arc's locale, load a fresh translator whenever the UI language changes and pass the new one as `value.catalog`.
- For Norwegian Bokmål install `@cratis/components.locale.nb` at the same version as `@cratis/components` (its range covers one minor line). In an Arc app, run `cratis-l10n build` and `cratis-l10n check` and use the generated `packLoaders.components` in the registry (see `cratis-arc-localize-application`, `references/typescript-tooling.md`).
- Inputs of the templates (the named values a message uses):

| Catalog ID | Named inputs |
| --- | --- |
| `components.paginator.page` | `page` |
| `components.paginator.range` | `start`, `end`, `total` |
| `components.columnFilter.filterTriggerAriaLabel` | `field` |
| `components.columnFilter.valueAriaLabel` | `field` |
| `components.columnFilter.matchModeLabel` | `mode`, `defaultLabel` |
| `components.command.validationAnnouncement` | `count`, `firstMessage` |
| `components.controls.removeItem` | `item` |

- The legacy `messagePacks="builtin"` prop and the automatic Bokmål registration of `ArcComponentsProvider` without a catalog or registry still work and log a deprecation warning. Never use them in new code.

## Override a label

Resolution order for every label, first match wins:

1. The prop on the component instance.
2. `value.messages`.
3. The deprecated `value.locales` entry for the active locale (old paginator and date labels only).
4. The supplied `value.catalog`.
5. English.

- Overrides merge per key. Override one key without restating its group.
- Function-valued keys stay functions: supply a function, never a string.
- For a language without a catalog, supply every label the application renders through `value.messages`, or write a catalog.

```tsx
<ArcComponentsProvider value={{ messages: { paginator: { page: number => `Side ${number}` } } }}>
    {/* routes */}
</ArcComponentsProvider>
```

Keep a `value` object stable (module-level or memoized), as for any Components provider.

## Message groups

`value.messages` (`CratisComponentsMessages`) has thirteen groups. Every key is optional. A key is a string unless a signature is shown; those keys build the text from values.

| Group | Labels for | Keys |
| --- | --- | --- |
| `paginator` | Table paging | `navigation`, `first`, `previous`, `next`, `last`, `pages`, `page: (page: number) => string`, `range: (start: number, end: number, total: number) => string` |
| `datePicker` | Date field and calendar actions | `today`, `clear`, `openCalendar`, `previousMonth`, `nextMonth`, `label` |
| `dropdown` | Dropdown actions | `showOptions`, `clearSelection` |
| `dialog` | Buttons of every Components dialog | `ok`, `cancel`, `yes`, `no`, `close`, `refused` (announced when a confirm is refused and the dialog stays open) |
| `stepper` | Step navigation | `next`, `previous`, `submit` |
| `notifications` | Toasts | `dismiss`, `region` |
| `dataTable` | Table selection, search and query states | `selectRow`, `selectAllRows`, `sortAscending`, `sortDescending`, `search`, `searchAriaLabel`, `loading`, `failed`, `unauthorized`, `filteredEmpty`, `filteredEmptyServer` |
| `filter` | Filter panel and its option lists | `label`, `searchAriaLabel`, `searchPlaceholder`, `searchFallback`, `empty`, `noMatches`, `clearFilter`, `clearRange`, `minimum`, `maximum`, `items` |
| `columnFilter` | Column filter popup | `filterTriggerAriaLabel: (field: string) => string`, `valueAriaLabel: (field: string) => string`, `matchModeAriaLabel`, `matchModeLabel: (mode: string, defaultLabel: string) => string`, `clear`, `apply`, `true`, `false` |
| `toolbar` | Toolbar names | `label`, `closeDrawer` |
| `command` | Command form feedback | `validationAnnouncement: (count: number, firstMessage: string) => string`, `guidFormat`, `guidRequired`, `showPassword`, `hidePassword` |
| `controls` | Remove buttons on chips and tags | `remove`, `removeItem: (item: string) => string` |
| `languageSelector` | Language switcher | `label` |

The Norwegian Bokmål pack leaves `filter.searchAriaLabel` unset so the search placeholder names the input; set it only when the placeholder is not a fitting name.

## Language switcher

`LanguageSelector` from `@cratis/components/Localization` is a native select of languages; `variant='segmented'` renders a native radio group instead, and `labels` (by language tag) replaces a language's own name.

- **Under Arc's locale it needs no props.** It lists the languages Arc supports and asks Arc to switch; nothing reloads.
- Each language is shown in its own name (for example "English", "Norsk bokmål"). When two supported tags share a language, each of them that carries a region adds it; a tag without a region shows the language name alone.
- **It renders nothing** when it has no selected language, no options or no change handler. That is the case when `<Arc>` has no locale configured and you pass no props.
- **Application-owned state:** pass `value`, `options` (language tags) and `onChange`; each one you pass replaces Arc's. Without Arc, wrap the subtree in `LanguageProvider` (`value`, `options`, `onChange`) instead: the selector reads its props first, then the nearest `LanguageProvider`, then Arc's locale. `useLanguage()` ignores selector props and reads only `LanguageProvider`, then Arc's locale; it is empty without either, so share application-owned state through `LanguageProvider` when your own switcher needs it.
- A `value` outside `options` selects the first option with the same language; with no such option nothing is selected.
- Accessible name: the `languageSelector.label` message by default. Pass `label` to name it yourself. For the native select you can instead give `pt.root` an `id` and associate a visible `<label htmlFor>`; the `segmented` radio group is not named by `<label htmlFor>`, so use `label` or `pt.root` `aria-labelledby`.
- Styling: `className`, and `pt.root` / `pt.option` for other attributes.

```tsx
const [locale, setLocale] = useState('en-US');

<CratisComponentsProvider value={{ locale, catalog }}>
    <LanguageSelector value={locale} options={['en-US', 'nb-NO']} onChange={setLocale} />
    {/* routes */}
</CratisComponentsProvider>
```

When the app uses per-area stylesheets, load `@cratis/components/Localization/styles` or `@cratis/components/Common/styles`, not both: they are the same sheet.

## Format values

In a component, call `useFormatting()` from `@cratis/components/Formatting`. It returns the active format locale as `locale` and four helpers bound to it, and it updates when the format locale changes.

| The value is | Helper | Notes |
| --- | --- | --- |
| A date without a time (due date, birthday) | `formatCalendarDate({ year, month, day }, options?)` | `month` and `day` are one-based. The day never shifts with the time zone; it accepts no `timeZone`. |
| A point in time (when something happened) | `formatInstant(value, options?)` | Takes a `Date`, or an ISO string with a time that ends in `Z` or an offset. Shows the viewer's time zone unless `options.timeZone` names another. |
| A number | `formatNumber(value, options?)` | `options` are `Intl.NumberFormat` options. |
| Month names | `getMonthNames(width?)` | Twelve names in calendar order; `long` (default), `short` or `narrow`. |

```tsx
import { useFormatting } from '@cratis/components/Formatting';

const DueDate = ({ year, month, day }: { year: number; month: number; day: number }) => {
    const { formatCalendarDate } = useFormatting();
    return <span>{formatCalendarDate({ year, month, day }, { dateStyle: 'medium' })}</span>;
};
```

- Absent or invalid input returns an empty string, never a shifted date; `getMonthNames` returns an empty array for an invalid locale. `formatInstant` returns an empty string for a date-only string and for a string without `Z` or an offset.
- Outside React, import the same four functions from `@cratis/components/Formatting` and pass the locale as the second argument (`getMonthNames` takes it first). They need no provider.
- Changing the language does not change the viewer's time zone.
- **One field in another format (edge case):** `formatLocale` on `DatePickerInput` or `NumberInput` overrides the provider for that field. The calendar popover and the control's labels stay in the UI language.

## Avoid

- Changing `locale` to get a date or number format. Set `formatLocale`.
- Setting `locale` and expecting translated labels without a `catalogRegistry` or `value.catalog`.
- Formatting a date-only value with `formatInstant`, or building a `Date` from one to format it. Use `formatCalendarDate`.
- Translating by hand what a catalog already covers. Override single keys only.
- Replacing a function-valued key with a string.
- Nesting `ArcComponentsProvider` with another Components provider.
