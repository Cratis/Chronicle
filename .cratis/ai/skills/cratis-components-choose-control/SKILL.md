---
name: cratis-components-choose-control
description: Use when choosing or binding a standalone Cratis Components control to local React state — text, numbers, dates, searchable or fixed choices, toggles, tabs, tags, buttons, tooltips, breadcrumbs, page framing, status display, a markdown field or an icon field. Not for fields of an Arc command form (use cratis-components-submit-form).
compatibility: Requires react and @cratis/components.
---
<!-- cratis-ai-managed: skills/cratis-components-choose-control/SKILL.md -->

# Choose and bind a Components control

## Contents

- What these controls are
- When to use which control
- How they behave at runtime
- Default path
- Capability catalog
- Pitfalls

## What these controls are

The Common, Dropdown, Display, MarkdownEditor and IconPicker areas of Cratis Components hold standalone, controlled controls. The application owns the value; the control renders it and reports the next semantic value: text, a number or `null`, a date or `null`, an option key, a list, a checked flag, or a qualified icon identity. Nothing binds to an Arc command or query, so saving is the application's job. Cratis Components ships only for React.

## When to use which control

| Decision | Choose | Instead, when |
|---|---|---|
| Pick one entity by typing (it may load, fail or need "add new") | `ComboBox` | A known, small set, or several values at once → `Dropdown` |
| A number that may be empty, with locale grouping, bounds or adornments | `NumberInput` | A plain native number box reporting every keystroke → `NumericInput` |
| A value from a few visible options that changes a mode or view | `ToggleGroup` | The choice reveals a panel of content → `Tabs`; native form radios → `Radio` sharing one `name` |
| Yes/no | `Checkbox` | An on/off setting that should announce as a switch → `Switch` |
| Measured progress / unknown duration / content not loaded yet | `ProgressBar` / `ProgressSpinner` / `Skeleton` | — |
| A row of page-level actions | `ActionMenubar` | Tools beside a canvas → `cratis-components-compose-toolbar` |
| Actions for one row, or an overflow of rarer actions | `Menu` | Actions on a list's selected row → DataPage in `cratis-components-display-list` |
| A small form beside the control that opens it | `Menu` with `role='dialog'` | A title, a footer or blocking the page → `Dialog` |
| Where the current route sits in a hierarchy | `Breadcrumbs` | A path through nested data → `ObjectNavigationalBar` in `cratis-components-edit-schema-data` |

Use another skill for: query-backed lists and tables (`cratis-components-display-list`), dialogs and toasts (`cratis-components-coordinate-feedback`), provider, locale and theme setup (`cratis-components-theme-application`), checking names, focus and announcements (`cratis-components-accessibility`).

## How they behave at runtime

- **Controlled values.** Pass `value` and `onChange` (`checked` for `Checkbox`, `Switch`, `Radio`); a state setter works directly. `Radio` reports only becoming checked, so set the group's value from it. Text, boolean, `NumericInput`, `DatePickerInput` and `Dropdown` callbacks also receive change metadata: `source` (`user`, `programmatic`, `reset`) and the native event when one exists.
- **Committed, not keystroke, values.** `NumberInput` reports only on commit (Enter, blur, whole-input paste, a step), with the reason in `onCommit`; text that cannot form a number reverts. A commit clamps to `min`/`max`, snaps to `step` and rounds to the fraction policy. A controlled value outside that policy is normalized and reported once; until the owner accepts it, the control shows the original and withholds its named form value. `NumericInput` reports every edit, and an empty value (not `null`) for empty or unparsable text. `DatePickerInput` reports a complete date, and `null` once every segment is cleared; clearing one segment keeps the last date silently.
- **Keys, not labels.** `ComboBox` emits the option `key`; `Dropdown` emits the option's value field, not the object, and with `multiple` the whole next list. `ComboBox` search text is separate state from the selection. Opening a `ComboBox` explicitly (its button, ArrowDown, or focus with `openOnFocus`) shows every supplied option; typing filters again. Its footer `action` handler is not awaited: show busy state and failures yourself.
- **Dates are local.** Conversions use the browser's time zone; date-only mode emits local midnight.
- **You validate.** `invalid` drives the invalid state. Out-of-range dates are not flagged. `NumberInput` and `ComboBox` render `errorMessage`; `IconPicker` renders `validationMessage`, which implies invalid unless `invalid` is set explicitly; elsewhere render your own message and reference it with `aria-describedby`.
- **Read-only and disabled.** `readOnly` (text, number and date inputs, `ComboBox`, `Checkbox`, `Switch`, `Radio`, `MarkdownEditor`, `IconPicker`) blocks changes but keeps the value visible, focusable and, for a named field, posted. `disabled` also removes focus and, for native fields and `NumberInput`, the posted value. `Dropdown`, `ToggleGroup`, `Tabs` and `TagGroup` have no `readOnly`: use `disabled` or a `Display` component; `TagGroup` with `editable` off hides only the entry.
- **Form submission.** Under `name` a surrounding form receives: the text or number of `TextInput`, `TextArea`, `NumericInput`, `NumberInput`; the `value` of a checked `Checkbox`, `Switch` or `Radio`; the `ComboBox` key; an internal option key (not your value) from `Dropdown`. `DatePickerInput`, `ToggleGroup`, `Tabs`, `TagGroup`, `MarkdownEditor` and `IconPicker` post nothing. Build submissions from the semantic values you hold, not from form data.
- **Locale and labels.** The nearest `CratisComponentsProvider` supplies the locale (`en-US` when its value sets none) and shared labels; per-instance props or `labels` override them. Without a provider, `DatePickerInput` falls back to the browser's locale.
- **Styling.** Most controls take `pt`, per-part attributes, and expose `data-cratis-part` and state attributes such as `data-disabled`, `data-invalid` and `data-readonly`.

## Default path

1. Mount `CratisComponentsProvider` once at the application root and load the Components stylesheet (see `cratis-components-theme-application`).
2. Choose with the table above; import from the control's area, not the package root (provider and configuration only). `Menu` has no value: follow its reference, not steps 3–8.
3. Hold the semantic value in component state: a key or identity (never a label), a number or `null`, a date or `null`, a list, a checked flag.
4. Pass `value` (or `checked`) and `onChange`. Add only the options the field needs.
5. Name the control itself: a visible label tied to its `id`; for the groups `DatePickerInput`, `ToggleGroup`, `Tabs` and `TagGroup`, which a label element cannot name, `aria-labelledby` pointing at the visible label; otherwise `aria-label`.
6. Set `invalid` from your own validation and show the message with the control's message prop or `aria-describedby`.
7. Save by building the command or request from state.
8. Verify: find the control by its accessible name, change it with the keyboard, and see state hold the semantic value; clearing gives `null` (an empty list for lists, an empty value for `NumericInput`; `NumberInput` after Tab or Enter).

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed. Components is React-only: its code lives in the typescript reference.

Neutral guidance:

- [Collection selection](references/collections.md): remote search, "add new", tag lists, value versus panel.
- [Breadcrumbs and field names](references/breadcrumbs-and-labels.md).
- [Menu](references/menu.md): read for row actions, an overflow menu or an anchored form.
- [From PrimeReact](references/from-primereact.md): read when replacing direct PrimeReact use.

## Capability catalog

"Field options" means `id`, `name`, `disabled`, `readOnly`, `invalid`, `required`, `placeholder`, `aria-label`, `aria-labelledby`, `aria-describedby`, `description` (help text), `errorMessage` (invalid-state message), `className`, `pt`.

### Text, numbers and dates (Common)

- **TextInput** — one line of text. `type` (`text`, `email`, `password`, `search`, `tel`, `url`), `invalid`, `onChange` (text, metadata), `pt`, every native input attribute; `value` (controlled) or `defaultValue` (uncontrolled); element ref.
- **TextArea** — multiline text; same contract as `TextInput` without `type`.
- **NumberInput** — nullable, locale-formatted number. `value` (number or `null`), `onChange` (committed number or `null`), `onCommit` (value and `NumberInputCommitReason` `Blur`, `Enter`, `Paste` or `Step`); `locale` (one-control override); `useGrouping` (on); `minimumFractionDigits`/`maximumFractionDigits` (equal for fixed precision); `min`, `max`, `step` (1); `showSteppers` (on; arrow keys step either way); `prefix`/`suffix` (outside the value, announced as description); field options.
- **NumericInput** — plain native number input for per-keystroke values. `value` (unset = empty), `onChange` on every edit (number, or empty when empty or unparsable; metadata), `invalid`, `pt`, native attributes.
- **DatePickerInput** — date or date-time via locale-ordered segments and a calendar. `value`, `onChange` (date or `null`, metadata), `onBlur` (also as focus moves inside); `showTime` (hour and minute), `hourFormat` `12`/`24` (locale default), `minDate`/`maxDate` (bound calendar and Today), `showButtonBar` (Today and Clear), `showIcon` (on; Alt+ArrowDown opens anyway), `isNonModal` (first outside click reaches another control), `placeholder` (also fallback name), `openCalendarLabel`, `todayLabel`, `clearLabel`, `id` (the segment group), `invalid`, `disabled`, `readOnly`, `aria-*`, `className`, `style`, `pt`. No `name` or per-instance locale. Ignored: `dateFormat`, `ptOptions`, `unstyled`.

### Choices and collections (Common, Dropdown)

- **ComboBox** — single-select entity picker searched by typing. `options` (`key`, `label`, `description`, `disabled`), `value` (key or `null`), `onChange` (key or `null`); `inputValue`/`onInputChange` to own or observe the search text; `filter` `contains` (default), `startsWith`, `none` (you filter or query); `openOnFocus`; `loading` with `loadingMessage`, `failure` (alert content), `emptyMessage`; `action` (`label`, `onAction` receiving the search text) adds a footer row that does not select; `optionLayout` `inline` or `stacked` (descriptions under labels); field options (`name` posts the key).
- **Dropdown** (Dropdown area) — one or several values from a known set. `value` (a list with `multiple`), `options` (primitives, or objects with detected `label`/`value` fields), `optionLabel`/`optionValue` (other field names), `placeholder`, `filter` + `filterPlaceholder` (type to narrow), `multiple` (native multi-select, searchable with `filter`), `showClear` (emits `null` or an empty list), `onChange` (value, metadata), `onBlur`, `invalid`, `disabled`, `id`, `name` (posts an internal option key), `tabIndex`, `aria-*`, `className`/`style` (outer wrapper), `pt` (`trigger`/`clear` `aria-label` rename those actions). Write current names, not legacy aliases (see Dropdown in your language reference).
- **ToggleGroup** — exactly one value from visible options; radio-group semantics, one Tab stop, arrows move focus, Space or Enter selects. `options` (`value`, `label`, `icon`, `disabled`), `value`, `onChange` (value), `disabled`, `invalid`, `aria-*`, `className`, `pt`.
- **Tabs** — panels of content; arrow keys select tab and panel. `tabs` (`id`, `label`, `content`, `disabled`), `value` (tab id), `onChange` (id), `disabled`, `aria-label`/`aria-labelledby`, `className`, `pt`.
- **TagGroup** — editable list of strings. `value`, `onChange` (the whole next list); `editable` (on), `separators` (`,`; Enter and blur also commit), `allowDuplicates`; `placeholder`, `removeLabel` (names each remove button from its value), `removeIcon`; `disabled` blocks adding and removing; `invalid`, `id`, `aria-*`, `className`, `pt`.
- **Checkbox** / **Switch** — boolean (`Switch` has switch semantics). `checked` (or `defaultChecked`), `label`, `onChange` (checked, metadata), `readOnly`, `invalid`, `pt`, native checkbox attributes (`name`, `value`).
- **Radio** — one native option; the browser groups radios that share `name`. `name` and `value` required, `checked`, `label`, `onChange` (only on becoming checked), `readOnly`, `invalid`, `pt`, native attributes. No group state or keyboard orchestration is added.

### Actions, navigation and structure (Common)

- **Button** — `label` or children, `icon`, `loading`, `variant` (`solid` default, `outline`, `ghost`, `link`), `tone` (`neutral`, `accent`, `positive`, `caution`, `critical`; omit for the primary action), `shape` (`default`, `pill`), `size` (`small`, `normal`, `large`), `type` (`button` by default, so pass `submit` to submit a form), `tooltip` + `tooltipOptions` (`position`, `className`), `disabled`, `title`, `autoFocus`, `style`, `pt` (`root`, `icon`, `label`, `spinner`), native button attributes. Deprecated: `text`, `link`, `outlined`, `rounded`, `severity` (use `variant`, `shape`, `tone`).
- **IconButton** — icon-only `Button`; `icon` and `aria-label` required; other `Button` props, including `pt`, except `label`/children.
- **Tooltip** — wraps exactly one focusable element; shows non-interactive `content` on hover and keyboard focus. `position` (`top`, `right`, `bottom`, `left`), `disabled` (suppresses it), `className` (on the trigger element). Empty, `null` or boolean content also disables it.
- **ActionMenubar** — flat toolbar of page actions. `model` items (`label`, also the name; `icon`, `command`, `disabled`, `className`, `severity` as tone, `template` replaces rendering), `focusMode` `ToolbarFocusMode.Arrows` (default), `SingleTabStop`, `None` (native focus only), `aria-label` (no default), `className`, `pt` (applied to every action button). Ignored: `ptOptions`, `unstyled`.
- **Breadcrumbs** — route trail, outermost first. `items` (`label`, `href`; do not write the legacy `onNavigate`, which runs in addition to `href`), `separator` (decorative; slash by default), `aria-label` (name it when a page has several trails), `className`, `pt` (`root`, `item`, `link`, `separator`; class, style, title and data attributes only). The last item is the current page and never navigates; routing comes from the provider.
- **Page** — root of a routed view: full-height column whose `main` clips overflow; scroll in a child. `title` (required; an `h1` only with `showTitle`; set the browser tab title yourself), `showTitle`, `landmark` (on; off renders a `div`), `panel` (adds an unstyled `panel` class), `div` attributes.
- **Surface** — non-interactive semantic region. `as` (`div` default, `section`, `article`), HTML attributes, `pt`, element ref.
- **FormElement** — leading icon beside an input you own. `icon` and children required; holds no value, names nothing.
- **ErrorBoundary** — isolates render failures of a section. `fallback`: content, or a function of `reset` returning content (`null` renders nothing); `onError` (error and info; replaces console reporting), `onReset` (synchronous, before retry). Retry remounts the children, losing local state. Not caught: event handlers, async work, server rendering, its own fallback.
- **IconDisplay** — renders an `Icon`: a React node, or a complete consumer icon-font class string. `icon`, `className` (string icons only); no accessibility attributes. `normalizeIconClass` returns an object whose `className` is the trimmed class (empty renders nothing).

### Status display (Display)

- **Tag** — short status. `value` or children, `severity` (`secondary`, `success`, `info`, `warn`, `danger`, `contrast`), `rounded`, `icon` (a string is an icon-font class), `className`.
- **Badge** — count or marker on another element. `value` or children, `severity` (as `Tag`), `size` (`small`, `large`, `xlarge`), `shape` `circle`, `className`.
- **Chip** — a selected value or active filter as a token. `label`, `icon`, `removable` + `onRemove` (you remove it), `removeAriaLabel` ("Remove"), `className`.
- **Avatar** — person or entity. `image` + `alt` (empty = decorative), else `icon`, else `label` (initials); `size` (`normal`, `large`, `xlarge`), `className`.
- **Message** — inline result or guidance. `severity` (`info` default, `success`, `warn`, `error`, `secondary`, `contrast`), children or `text`, `icon` or `false`, `live` (on: `error` alerts, others are a status; off only inside an existing live region), `className`.
- **ProgressBar** — `value` 0–100, `mode` `determinate` (default) or `indeterminate`, `showValue` (on), `aria-label` ("Progress"; name the operation), `aria-labelledby`, `className`.
- **ProgressSpinner** — indeterminate status. `aria-label` ("Loading"; localize it), `style`, `className`.
- **Skeleton** — loading placeholder hidden from assistive technology; announce slow loads separately. `width` (100%), `height` (1rem; both sides with `circle`), `borderRadius`, `circle`, `className`.

### Markdown field (MarkdownEditor)

- **MarkdownEditor** — controlled markdown with a formatting toolbar. `value`, `onChange` (text), `onBlur`, `placeholder`, `height` (320 px when the container leaves height to content), `initialMode` (`MarkdownEditorMode.Write` or `Preview`), `autoFocus`, `disabled`, `readOnly`, `invalid`, `formats` (groups of `MarkdownFormat`, or `false` for no toolbar), `renderPreview` (your markdown renderer; the preview toggle appears only with it), `completions`, `uploadFile` (resolves a file to the markdown to insert), `onUploadFailed` (file and error), `labels` (every rendered or announced text), `id`, `aria-*`, `className`, `pt` (box, toolbar, buttons, writing area, preview, upload status, suggestions).
- **MarkdownFormat** — eleven formats, `Bold` to `TaskList` (see your language reference); each toggles, except `Link`, which only inserts a link. Control/Command+B, +I and +K apply bold, italic and link.
- **MarkdownCompletion** — `trigger` (a string after whitespace or at line start, or a pattern ending at the caret whose `query` group, first group or whole match is the query), `allowSpaces`, `minimumQueryLength` (0), `debounce` (150 ms), `suggest` (query and cancellation `signal` → suggestions with `id`, `insertText`, `label`, `detail`, `annotation`, now or later; stale or rejected answers are dropped, empty closes the list), `label`, `renderSuggestion`. Choosing inserts `insertText`.
- **Helpers** — default formats and labels, applying a format to text: see your language reference.

### Icon field (IconPicker)

- **IconPicker** — searchable popout over an application-supplied catalog. `value` (`library`, `key`, optional `variant`; `null` when empty), `onChange` (a chosen icon only, never a clear), `catalog`, `allowed` (list of values or a predicate over entries; others stay visible but unselectable), `readOnly`, `disabled`, `invalid`, `validationMessage` (implies invalid unless `invalid` is set), `placement` (`bottom start` default; `bottom`, `top`, `start` and `end` variants), `compactGroupSize` (12 per category before "Show all"), `labels`, `id` (the trigger), `aria-*` (the selected icon's name is appended), `className`, `pt`.
- **IconPickerCatalog** — `libraries` (`id`, `name`, `version`, `attribution`), `icons` (identity plus `name`, `categories`, `tags`, `aliases`, `deprecated`, `renderPreview`), `status` `ready` (default), `loading` or `error`, `error` message. A new `icons` list rebuilds the search index; a selection absent from a ready catalog shows as missing.
- **Helpers** — comparing, persisting and formatting values; checking allowed catalog entries: see your language reference.

## Pitfalls

- A label on a wrapper element, or tied to `DatePickerInput`'s `id`, leaves the field unnamed.
- Storing a `ComboBox` or `Dropdown` label instead of its key breaks when two options share a label.
- `ToggleGroup` and `Tabs` selections are not navigation events; update the owning state yourself.
- Tooltip content does not replace the trigger's accessible name, which is why `IconButton` requires `aria-label`.
- Changing an `ErrorBoundary`'s props does not reset it; retry, or give it a new `key`.
