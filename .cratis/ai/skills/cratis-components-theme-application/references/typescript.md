<!-- cratis-ai-managed: skills/cratis-components-theme-application/references/typescript.md -->
# Configure Components styles and providers in TypeScript (React)

## Contents

- Install prerequisites
- Stylesheet entry
- Provider
- Scheme and themed subtrees
- Parts and pt
- Renderer adapters and overlays
- Topic references
- Configuration helpers
- When it goes off the usual path
- Related skills

Cratis Components is React-only; this reference applies whatever SDK the backend uses. Names such as `operator-admin`, `overlay-root`, `HelpAction` and `#651d9b` are illustrative.

## Install prerequisites

`@cratis/components` declares its requirements as peers; a strict installer needs each required one installed explicitly. `pixi.js` and `tsyringe` are optional peers.

- **React 19**, with `react-dom`.
- **`@cratis/arc` and `@cratis/arc.react`**, both on the version the generated proxies were produced with, inside the range the package declares. Update the two together.
- **`@cratis/fundamentals`**.
- **`reflect-metadata`**: import it once in the application entry, before the stylesheet and the application code.
- **`pixi.js` (optional)**: install it when the app imports from the `Canvas` or `PivotViewer` subpath, even before anything is mounted; those modules import it.
- `tsyringe` is an optional peer that Components never imports; Arc React brings it. Do not add it for Components.
- Nothing else: no UI kit, theme runtime or icon package. Renderer adapters are separate packages (see Renderer adapters and overlays).

## Stylesheet entry

Put the package imports in one local CSS file and import that file once from the application entry. JavaScript component imports load no CSS.

```css
/* src/index.css */
@import '@cratis/components/tokens';
@import '@cratis/components/styles';
@import '@cratis/components/theme'; /* optional baseline */

/* Product token overrides and part rules follow, unlayered.
   Copy the scheme selector blocks from the palette reference. */
```

```tsx
// src/main.tsx
import 'reflect-metadata';
import './index.css';
```

- **Prefer the CSS file over TypeScript imports of the package sheets.** The stylesheet subpaths ship no type declarations, so `import '@cratis/components/tokens'` in a `.ts`/`.tsx` file can fail type checking with `TS2882` on TypeScript 6, when the compiler checks side-effect imports and finds no matching declaration. If you import them from TypeScript anyway, declare each subpath once in a project `.d.ts` (`declare module '@cratis/components/tokens';`, one line per subpath). Vite projects type the local `./index.css` import through `vite/client`; other setups add `declare module '*.css';`.
- **Per-area sheets** replace `styles` in the same file:

```css
@import '@cratis/components/tokens';
@import '@cratis/components/styles/base';
@import '@cratis/components/Dialogs/styles';
@import '@cratis/components/DataTables/styles';
@import '@cratis/components/theme';
```

- **A lazily loaded surface** gets its own small CSS file (for example `@import '@cratis/components/PivotViewer/styles';`) imported from the module that the lazy route loads. `styles/base` must already be loaded by the entry file.
- **Designsystemet host:** `@import '@digdir/designsystemet-css';`, then the organisation theme CSS, then `tokens`, `themes/designsystemet` and `styles`. Never add `theme`.
- **Host cascade layers:** declare the order before any stylesheet is parsed, for example in an inline `<style>` in `index.html`: `@layer properties, theme, base, cratis-theme, cratis-components, cratis-utilities, components, utilities;`.

## Provider

Mount one `CratisComponentsProvider` from `@cratis/components` inside `<Arc>` from `@cratis/arc.react` (when you use Arc-bound components) and inside the router (when you pass `router`). Keep a static `value` at module level; build it with `useMemo` when it holds hooks or state.

```tsx
import { Arc } from '@cratis/arc.react';
import {
    CratisComponentsProvider,
    type CratisComponentsConfig,
    type DialogHeaderActionsRenderer,
} from '@cratis/components';
import { BrowserRouter, useHref, useNavigate } from 'react-router';
import { useMemo, type ReactNode } from 'react';
import { HelpAction } from './HelpAction';

const headerActions: DialogHeaderActionsRenderer = dialog =>
    dialog.isCommandDialog ? <HelpAction topic={dialog.title} /> : null;

const ComponentsRoot = ({ children }: { children: ReactNode }) => {
    const navigate = useNavigate();
    const value = useMemo<CratisComponentsConfig>(() => ({
        locale: 'en-GB',
        messages: { dialog: { ok: 'Save' }, dataTable: { search: 'Filter rows' } },
        icons: { sortAscending: '▲', sortDescending: '▼', clear: null },
        router: { navigate, useHref },
    }), [navigate]);

    return (
        <CratisComponentsProvider value={value} dialogHeaderActions={headerActions} toaster>
            {children}
        </CratisComponentsProvider>
    );
};

export const App = () => (
    <Arc>
        <BrowserRouter>
            <ComponentsRoot>{/* routes */}</ComponentsRoot>
        </BrowserRouter>
    </Arc>
);
```

- **Shared dialogs:** if the app calls Arc's confirmation or busy-indicator hooks, also mount Arc's `DialogComponents` host (`@cratis/arc.react/dialogs`) once inside this root, with the Components dialog renderers. Without it those calls resolve `DialogResult.Cancelled` immediately and nothing renders. The wiring is in `cratis-components-coordinate-feedback`.
- `value` (`CratisComponentsConfig`): `locale` (UI language), `formatLocale` (date and number format; follows `locale` when omitted), `messages` (below), `icons` (`close`, `remove`, `expand`, `sortAscending`, `sortDescending`, `previous`, `next`, `clear`; any `ReactNode` or `null`), `router` (`CratisComponentsRouter`: `navigate(href)`, optional `useHref(href)` hook), `dialogHeaderActions`. `locales` is deprecated; use `messages`.
- `messages` (`CratisComponentsMessages`): partial maps merge per key. Every group, key and signature, the shipped message packs and the resolution order are in [localization](localization.md).
- `value.catalog`: the translator for Components-owned labels in the UI language; labels it lacks stay English. `ArcComponentsProvider` from `@cratis/components/Localization` replaces this provider when the app follows Arc's locale; see [localization](localization.md).
- `dialogHeaderActions` prop: a `DialogHeaderActionsRenderer`, `(dialog: DialogHeaderContext) => ReactNode`. The context has `dialogId`, `title`, `isCommandDialog` and optional `sliceLocation` (`{ module, feature, slice }`). Return `null` to add nothing. `dialogId` is also rendered as `data-cratis-dialog-id` on the dialog root, so tests and scripts can find that dialog with `[data-cratis-dialog-id='…']`. Per dialog, `Dialog`, `CommandDialog` and `StepperCommandDialog` take `headerActions` (rendered first), `hideGlobalHeaderActions` and `sliceLocation`.
- `toaster`: `true`, or `ToasterProps`: `position` (`ToasterPosition`: `'top-left'`, `'top-center'`, `'top-right'`, `'bottom-left'`, `'bottom-center'`, `'bottom-right'`; default `'top-right'`), `limit` (maximum visible toasts), `timeout` (default auto-dismiss in milliseconds), `dismissAriaLabel`, `regionAriaLabel`, `pt` (Toaster parts). The alternative is `<Toaster />` from `@cratis/components/Notifications`; never mount both.
- `library`, `libraryMode`, `rendererFallback`, `rendererSetup`, `overlayEnvironment`: see Renderer adapters and overlays.

## Scheme and themed subtrees

```tsx
// Explicit choice; remove the other class. Removing both returns to the system preference.
document.documentElement.classList.toggle('cratis-dark', scheme === 'dark');
document.documentElement.classList.toggle('cratis-light', scheme === 'light');
```

```tsx
<section className={`cratis-theme ${dark ? 'cratis-dark' : 'cratis-light'}`}>
    {children}
</section>
```

To brand such a subtree, add a product class and match it with the scheme-specific selectors from [palette](palette.md), for example `.cratis-theme.cratis-light.operator-admin`. A plain `.operator-admin` rule on the same element loses to `.cratis-theme.cratis-light` and `.cratis-theme.cratis-dark`.

Designsystemet hosts set `data-color-scheme` and `data-size` attributes instead of the classes.

## Parts and pt

`pt` maps a part key to ordinary HTML attributes for that element (`className`, `style`, `id`, `aria-*`, `data-*`, handlers). Classes and styles merge; the component's own behavior props win.

```tsx
<ComboBox pt={{ popover: { className: 'operator-options' } }} /* other props */ />
```

```css
.operator-options [data-cratis-part='optionLabel'] { font-weight: 600; }
.operator-admin [data-cratis-part='header-content'] { text-transform: uppercase; }
```

- **Key naming.** A key is normally the DOM part value in camelCase (`header-row` → `headerRow`; camelCase values such as `optionLabel` stay as they are). Exceptions:
  - Toolbar family and `ColumnFilterMenu` keys drop the prefix: `root` → `toolbar-group` / `toolbar-layout` / `toolbar-section` / `toolbar-separator`, `slot`, `incoming`, `outgoing` → `toolbar-slot…`, `context` → `toolbar-context`; `ToolbarFanOutItem` `root`, `trigger`, `panel` → `fanout-…`; `ToolbarFolder` parts are all `toolbar-folder…` values; `ColumnFilterMenu` `trigger`, `popover`, `menu`, `actions` → `filter-…`, plus `input`, `matchMode`, `apply`, `clear`.
  - `ToolbarButton` `root` marks `button`; `InputTextField` and `GuidField` `root` marks `input`.
  - `TablePaginator` `first`, `previous`, `next`, `last` take a nested Button parts map.
  - `Dropdown` also accepts legacy `select`, merged into `root`, and legacy `input`, merged into the single-select `trigger`, the `filter` input and the multi-select `multiple` element, so a legacy `input` class also styles the trigger. Use `root`, `trigger`, `filter` and `multiple`.
- **No key:** DataTable `header-content`, `sort`, `select-all` and Dialog `busy-scope`. Style them with CSS on the part.
- **No `pt` at all:** `Message`, `Tag`, `Chip`, `Badge`, `Avatar`, `Skeleton`, `ProgressBar` and `ProgressSpinner` take `className` only; target their parts from that class. `Tooltip` also takes only `className`, but it lands on the trigger; the popup is portalled into the overlay container, so target it with `[data-cratis-part='popup']` and match its state by presence (`[data-open]`), because adapter popups emit an empty value.
- **Wrappers route parts to what they compose:**
  - `DataPage`: `tablePt` (DataTable parts of the inner table), `paginatorPt` (TablePaginator parts) and `menubarPt` (Button parts, applied to each action-menubar button); `tableClassName`, `paginatorClassName` and `menubarClassName` add a class to each.
  - `DataTableForQuery` / `DataTableForObservableQuery`: their own `pt` and `className` target the table; `paginatorPt` and `paginatorClassName` target its paginator.
  - `Column`: `filterPt` (ColumnFilterMenu parts of that column's filter popup).
  - `StepperCommandDialog`: its own `pt` targets the inner stepper (CommandStepper parts, typed `StepperParts` from `@cratis/components/CommandDialog`, the same type `CommandStepper` takes); `dialogPt` and `dialogClassName` target the outer Dialog.
  - `CommandDialog` takes the Dialog `pt` directly.
- **Typed part names:** `@cratis/components/types` exports `cratisParts` (component → part names), `cratisPartStates` (component → part → canonical states) and `cratisCanonicalPartStates`, with the types `PartsOf<Component>`, `PartStatesOf<Component, Part>`, `CratisPartsManifest`, `CratisPartStatesManifest` and `CratisCanonicalPartState`. Use them to type test selectors instead of hand-copied strings:

```ts
import type { PartsOf } from '@cratis/components/types';

const comboBoxPart = (name: PartsOf<'ComboBox'>) => `[data-cratis-part='${name}']`;
```

- `ptOptions`, `unstyled` and the wrapper variants (`tablePtOptions`, `tableUnstyled`, `paginatorPtOptions`, `menubarPtOptions`, `menubarUnstyled`, `dialogPtOptions`, `dialogUnstyled`) compile but do nothing; remove them.

## Renderer adapters and overlays

```tsx
import { muiUiLibrary } from '@cratis/components.mui';
import { ThemeProvider, createTheme } from '@mui/material/styles';

const productTheme = createTheme({ palette: { primary: { main: '#651d9b' } } });

<ThemeProvider theme={productTheme}>
    <CratisComponentsProvider value={value} library={muiUiLibrary}>{children}</CratisComponentsProvider>
</ThemeProvider>
```

```tsx
import { PrimeReactProvider } from '@primereact/core/config';
import Aura from '@primeuix/themes/aura';
import { primeReactUiLibrary } from '@cratis/components.primereact';

const licenseKey = import.meta.env.VITE_PRIMEUI_LICENSE_KEY;

<PrimeReactProvider license={licenseKey} theme={{ preset: Aura }}>
    <CratisComponentsProvider
        value={value}
        library={primeReactUiLibrary}
        rendererSetup={{ 'cratis-primereact.license-configured': Boolean(licenseKey) }}
    >
        {children}
    </CratisComponentsProvider>
</PrimeReactProvider>
```

- `primeReact10UiLibrary` (`@cratis/components.primereact10`): import one PrimeReact theme stylesheet once (for example `primereact/resources/themes/lara-light-cyan/theme.css`); an outer `PrimeReactProvider` from `primereact/api` is optional.
- `designsystemetUiLibrary` (`@cratis/components.designsystemet`): imports no CSS; load the Designsystemet entry shown in Stylesheet entry.
- MUI server rendering: create an Emotion cache per request and mount Emotion's `CacheProvider` outside `CratisComponentsProvider`.
- `libraryMode="degrade"` and `rendererFallback="throw"` are plain props on the provider. `degrade` does not suppress the PrimeReact adapter's `CRATIS-UI-1005`: its provider throws during render whenever the outer `PrimeReactProvider` or the attestation is missing.
- `overlayEnvironment` takes a `CratisOverlayEnvironment` from `@cratis/components/renderer`; define it at module level. Some consumers (adapter tooltips, `MarkdownEditor`) call `getContainer()` during render, including server rendering, so guard `document` and return `null` until the container exists:

```tsx
import type { CratisOverlayEnvironment } from '@cratis/components/renderer';

const overlays: CratisOverlayEnvironment = {
    getContainer: () =>
        typeof document === 'undefined' ? null : document.getElementById('overlay-root'),
};

<CratisComponentsProvider value={value} overlayEnvironment={overlays}>{children}</CratisComponentsProvider>
```

## Topic references

- [Author a renderer adapter](typescript-adapter-authoring.md): edge case, for a design system that no published adapter covers. It covers the manifest, slot contracts, package metadata and the conformance runner.

## Configuration helpers

All from `@cratis/components`:

- `cratisDefaults`: the default `CratisComponentsConfig` (`en-US` and English messages). It holds no icons; each icon site supplies its own built-in glyph.
- `mergeCratisComponentsConfig(value)`: the pure merge the provider performs; use it in tests or to precompute a config.
- `useCratisComponentsConfig()`: the resolved configuration of the nearest provider, for product components that need the wording. Its `locale` is the string you passed, even when the tag is invalid and Components formats with `en-US`; pass a valid BCP 47 tag.
- `useCratisIcon()`: returns a resolver `(name, builtIn, override?)`. It returns `override` when defined, else the registered icon (including `null`), else `builtIn`. Use it so product buttons follow the registered icons, for example `resolveIcon('close', '×', props.closeIcon)`.

## When it goes off the usual path

- **Controls look unstyled:** check that `./index.css` is imported by the entry and that the package imports come first. Then look for a missing area sheet; DataPage needs its own sheet for split details. Remove legacy vendor CSS only if the host no longer uses it directly.
- **A rule misses a popover or listbox:** overlays are portalled outside your wrapper. Put a class on the overlay part through `pt` and scope the rule to that class.
- **A tooltip rule does not apply:** the `className` passed to `Tooltip` lands on the trigger. Target the popup with `[data-cratis-part='popup']`, scoped to the overlay container when you need it narrower.
- **A state selector misses under an adapter:** match presence (`[data-open]`), not `[data-open='true']`; adapter tooltip popups emit an empty value.
- **A palette override fights system colors:** keep the override inside `@media (forced-colors: none)`.
- **A `pt` utility class loses to a component rule:** the host's first `@layer` statement does not place the Cratis layers before its utilities.
- **TypeScript rejects a stylesheet import:** move the import into the CSS file or add the module declaration.

Target documented parts, never guessed class names; a typed `pt` key is not always the DOM value. The provider configures messages and icons, not CSS themes. Components does not need Tailwind, but the application templates ship it: use utility classes for layout and spacing, `--cratis-*` tokens for color and surface, and a stylesheet beside the component for the rest. Reserve inline `style` for runtime-computed values.

## Related skills

- For the complete Arc host setup around the provider, use `cratis-arc-react-bind-slice`.
- For shared confirmation and busy dialogs and raising toasts, use `cratis-components-coordinate-feedback`.
- For palette selectors, read [Override the baseline palette](palette.md). For every token, read [Components tokens](tokens.md). For adapter coverage, read [Select an adapter](renderer-adapters.md). For every part value, read [Stable component parts](parts.md).
