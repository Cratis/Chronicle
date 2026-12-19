<!-- cratis-ai-managed: skills/cratis-components-choose-control/references/from-primereact.md -->
# From PrimeReact to Components

## Contents

- When this applies
- Default path
- Control mapping
- Dialog options
- Tables
- What has no Components equivalent
- Coexistence with PrimeReact
- Styling
- Pitfalls

## When this applies

An edge case: an application renders PrimeReact components directly and moves those screens to Cratis Components. Components has no PrimeReact dependency and exposes its own props, events, tokens and parts, never PrimeReact types. An application built on Components from the start needs none of this.

## Default path

1. Take one screen at a time.
2. Replace its imports with the mapping below. Import every component from its area; the package root holds only the provider and configuration.
3. Check dialog closing, table data and styling on that screen.
4. Keep PrimeReact for a widget with no Components equivalent until that widget is replaced.
5. Remove the PrimeReact provider last (see Coexistence).

## Control mapping

| PrimeReact | Components | Area |
|---|---|---|
| Button | `Button` | Common |
| Dialog | `Dialog` | Dialogs |
| Select / Dropdown | `Dropdown` | Dropdown |
| DataTable / Column | `DataTableCore` and `Column` | DataTables |
| TabView | `Tabs` | Common |
| SelectButton, single selection | `ToggleGroup` | Common |
| Tag, Badge, Message, Skeleton | `Tag`, `Badge`, `Message`, `Skeleton` | Display |
| Toast | `Toaster` and `toast` | Notifications |
| Inputs bound to an Arc command | The command form fields (`cratis-components-submit-form`) | CommandForm |

- Inputs held in local state map to the controls of this skill. Command form fields are for command properties only; they are not a general input suite.
- A control that needs no Components behaviour can be plain HTML.

## Dialog options

| PrimeReact Dialog | Components `Dialog` |
|---|---|
| `header` | `title`, a required string; other heading content goes in `subtitle` or `headerActions` |
| `visible` | `visible` |
| `onHide` | `onCancel` or `onClose`, by what closing means in the product |
| `footer` | `buttons` with custom content |
| A width in `style` | `width`, a CSS length as a string such as `'32rem'`, not a number |
| Pass-through slots | Parts through `pt` |

None of these is a drop-in rename. Check each dialog:

- A dialog you render yourself closes only when you change `visible`. Set it in your `onCancel`, `onConfirm` or `onClose` handler. The dialog context closes a dialog only when it was opened through the Arc dialog hooks.
- For a dialog opened through the Arc dialog hooks, the return value decides whether the dialog closes itself: `onCancel` and `onConfirm` let it close only by returning `true`, and `onClose` lets it close unless it returns `false`. A handler that returns nothing can still close the dialog by calling `closeDialog` from the dialog context, which is also how it returns a value. `onCancel` takes precedence over `onClose` for a dismissal.
- With a custom `buttons` footer, Escape, an outside press and the header close button are off by default. Turn them on with `dismissable`, or one at a time with `closeOnEscape`, `dismissOnOutsideClick` and `showCloseButton`.
- Components cannot tell which button of a custom footer confirms and which cancels: each button reports its own result, by changing `visible` or, for a dialog opened through the Arc dialog hooks, through the dialog context.

The closing rules and the dialog context are in `cratis-components-coordinate-feedback`.

## Tables

Choose the table by who owns the data (`cratis-components-display-list` has the contracts):

| Data | Table |
|---|---|
| A list already loaded in the client | `DataTableCore` |
| A paged Arc query | `DataTableForQuery` |
| An Arc query that also delivers later results | `DataTableForObservableQuery` |
| Either query, with actions and optional details | `DataPage` |

- On `DataTableCore`, rename `value` to `data`. A query-bound table has no row property: pass the query class as `query` and the table loads the rows.
- Replace every PrimeReact `Column` with the `Column` of the DataTables area, in a Components table and in `DataPage`. A PrimeReact `Column` left in place can look as if it works for the properties both share, but its PrimeReact-specific features do not carry over.
- A lazy table that only pages becomes a query-bound table as it is: the table pages the Arc query without `serverQuery`. Add `serverQuery` when sorting, column filters or search must cover the whole result. Its required `toArguments` turns the applied column filters and search text into query arguments, and the backend query must apply those arguments itself and return a result Arc can sort and page, so sorting and filtering cover the whole result before paging. The contract is in `cratis-components-display-list`.
- For a server source that is not an Arc query, control `DataTableCore` yourself: own `sort` and `onSortChange`, and set `rowProcessing` to `DataTableRowProcessing.None` so the table renders the rows as returned. The table then filters nothing itself: for column filters or search you keep, own `filters` with `onFilter` and `globalFilter` with `onGlobalFilterChange` too and send them to the source, or those controls will not change the rows.
- Replace compact size, stripes and column alignment with table parts, column classes or styles, and product CSS.

## What has no Components equivalent

Keep an application-owned or PrimeReact surface for these until it is replaced:

- Sidebars that stay open beside the page. A modal side sheet is `Dialog` with `placement` set to `start` or `end`.
- Timelines.
- Knobs.
- Button groups that select several values. `ToggleGroup` selects exactly one.
- Popovers that anchor to something other than the element that opens them. `Menu` covers an action list, and with the `dialog` role a form or other content, anchored to the trigger that opens it (see [Menu](menu.md)).
- Tables with row grouping or row expansion.

`Toolbar` is a tool palette for a canvas, not a replacement for a page action bar; use `ActionMenubar` or the DataPage action bar.

## Coexistence with PrimeReact

- While any screen still imports PrimeReact directly, keep its provider, styles, dependencies and license configuration for those screens. `CratisComponentsProvider` does not need the PrimeReact provider unless the `primeReactUiLibrary` renderer adapter is selected (see the last point); the provider order is in `cratis-arc-react-bind-slice`, reference `typescript-host.md`.
- Remove the PrimeReact root only when no direct PrimeReact import, PrimeIcons class or other PrimeReact use is left, and no PrimeReact renderer adapter is selected: `primeReactUiLibrary` needs the root, and `primeReact10UiLibrary` still needs the PrimeReact dependency and theme stylesheet. Then also remove its presets, license keys and global pass-through configuration.
- An application on PrimeReact 10 can move straight to Components. It does not have to adopt PrimeReact 11 first; keep PrimeReact 10 isolated to the screens not yet replaced.
- To keep the vendor look on basic controls, select a renderer adapter. An adapter restyles only the slots it declares and never recreates the PrimeReact API, so it does not replace this mapping. There are two. `primeReactUiLibrary` needs a `PrimeReactProvider` holding the license key outside `CratisComponentsProvider`, and `rendererSetup` on `CratisComponentsProvider` with `'cratis-primereact.license-configured'` set to `true`, even when no direct PrimeReact import is left; it fails at render without either. `primeReact10UiLibrary` uses your `PrimeReactProvider` when there is one and supplies its own otherwise. Coverage and setup are in `cratis-components-theme-application`, reference `renderer-adapters.md`.

## Styling

- Map product values to `--cratis-*` tokens.
- Replace `.p-*`, `data-scope` and `data-part` selectors with `data-cratis-part` selectors.
- Replace PrimeReact pass-through keys with the component's own `pt` parts.
- Replace PrimeIcons classes with React icon nodes or product-owned SVGs.

Tokens and parts are described in `cratis-components-theme-application`.

## Pitfalls

- A PrimeReact `Column` left inside a Components table or `DataPage` loses its PrimeReact-specific features even where it seems to render; use the `Column` of the DataTables area.
- Sorting or filtering in the client over one page of a query misleads the user: a query-bound table holds one page. Sort and filter the whole result on the server with `serverQuery`.
- Mapping `onHide` mechanically to one callback loses the difference between cancelling and closing; decide per dialog.
- Removing the PrimeReact provider while a direct import remains, or while the `primeReactUiLibrary` renderer adapter is selected, breaks the screens that depend on it.
- A migrated dialog that returns nothing from `onCancel` and does not close itself, or that gets a custom footer, can lose a way to close that the PrimeReact dialog had. Test Escape, the close button and every footer button.
