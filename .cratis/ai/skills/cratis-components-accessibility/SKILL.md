---
name: cratis-components-accessibility
description: Use when a Cratis Components screen needs accessible names, keyboard or focus behavior, field error association, status announcements or localized built-in labels, or when checking those before release. Not for colors, tokens or contrast theming (use cratis-components-theme-application).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-components-accessibility/SKILL.md -->

# Make Cratis Components accessible

## Contents

- How it behaves
- Default path
- Capability catalog
- Verify the screen

Cratis Components ship the roles, keyboard models, focus management, error association and live regions of their own controls. The application still owns every name it supplies, translating built-in text the message packs lack, page structure, route-change announcements and the verification of its workflows.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed. Cratis Components is React-only, so its props, enums and import paths are in the typescript reference. Names in examples are illustrative.

## How it behaves

- **Name resolution.** A built-in name or label resolves key by key: the instance's own prop wins, then the provider message, and a missing key falls back to lower sources ending in English. The localization reference has the full order. Translate through provider messages; use the instance prop only where one occurrence differs.
- **One owner per surface.** Each dialog, toolbar, picker and panel owns its focus and keys. A second modal, key handler or live region around it competes with it, causing a double focus move or a double announcement.
- **Announcements are local.** Components announce their own events (a message appearing, a toast, a refused dialog, a failed query) through their own live regions. Route changes, document titles and cross-screen status belong to the application.

## Default path

1. **Configure once.** Mount the components provider at the root with the user's language and the message packs on (see Provider and localization). For a language without a pack, supply messages for every message group in use. Done when switching the user's language changes the spoken names of dialog actions, paginator buttons and toast close buttons.
2. **Name every focusable control.** Point a visible label at the control, or pass the component's name prop. For a group control (toggle group, tabs, tag group, segmented date input), reference the visible label by id, because a group has no single labelable element. Icon-only buttons require a name; hide decorative icons from assistive technology. Done when every control in the accessibility tree has a meaningful, translated name and none is named by placeholder text alone.
3. **Use the built-in command fields.** In a command form or dialog, a field's title is its accessible name, and its validation errors are attached as a hidden description while the invalid state is exposed. Add only your own help text, by id. Done when an invalid submit leaves each field describing its help text and every error, once.
4. **Choose the dialog's initial focus.** Keep the default (the confirm button) for an ordinary dialog. For an irreversible or destructive confirmation, focus the dismissing button, because a second press of the key that opened the dialog confirms a focused confirm button. For a dialog that must be read first, or one with a custom footer or none, focus the title. Done when opening a destructive dialog by keyboard and pressing Enter again does not perform the action.
5. **Keep the built-in keyboard model.** Do not wrap components in another key handler or modal. Choose a different toolbar focus mode only when the default arrow model does not fit. Done when Tab, the arrow keys, Escape and Enter behave as the catalog describes, without application key handling.
6. **Verify** as described in Verify the screen.

## Capability catalog

### Provider and localization

- **Language, message packs and format:** see `cratis-components-theme-application` (`references/localization.md`). With a message pack on (English and Norwegian Bokmål ship), names in the message groups below are translated; other languages speak English until you supply messages. A name outside the groups (the data page actions menubar) needs its own prop.
- **Locale:** the UI language tag also sets the spoken strings of React Aria-based controls (step buttons, date segments); an invalid tag falls back to US English. Alone it turns on no message pack and sets no text direction.
- **Direction:** toolbar and menubar arrow keys follow the layout's CSS direction; set the document direction (`dir`) yourself for right-to-left languages.
- **Message groups:** dialog, stepper, paginator, data table, column filter, filter, toolbar, notifications, dropdown, date picker, command (validation summary, GUID errors, password toggle), controls (chip, tag removal) and language selector. Your language reference lists their keys and instance overrides.
- **Component label sets:** the schema, markdown, icon-picker and configuration editors, time machine, pivot viewer, canvas controls and chat take their own labels object instead of provider messages, merged over exported English defaults; pass only translated keys.

### Naming controls

- **Visible label:** a label element pointing at the control's id names every dropdown variant and the combo box; clicking it focuses the control. An explicit name or labelled-by prop wins over the discovered label. For the number input, also pass the label's id as labelled-by so its step buttons share the name.
- **Labelled-by for groups:** toggle groups, tabs, tag groups and the segmented date input take a labelled-by reference rather than a for-label. The built-in radio group field is named by its title; group standalone radios under a native fieldset and legend.
- **Name and description props:** name, labelled-by and described-by on every control that exposes them; supply labelled-by explicitly when the name must exist before hydration.
- **Icon button:** the accessible name is required; the icon is presentation.
- **Tooltip:** wraps one focusable control with supplementary, non-interactive content on hover and keyboard focus; the control still needs its own name. Put links or buttons in a dialog or inline region instead. Empty content disables it. Buttons and icon buttons also take a text-only tooltip.
- **Toolbar tools:** a tool button's and folder's required title, and a fan-out item's required tooltip, become the accessible name and the tooltip. A toolbar's name is its explicit name or labelled-by, then the provider fallback ("Tools"); name each one when a screen has several.
- **Action menubar:** name the menubar explicitly (there is no default). Each item's visible label is its name; an icon-only item needs a template that names itself.
- **Built-in command fields:** the name falls back to the field's title; an explicit name overrides it; a stable id targets the control or group.
- **Field sub-controls:** the rating field's per-star name builder, the chips field's remove-button name (text or builder) and the calendar field's open-calendar name.
- **Collection sub-controls:** the tag group's remove-button name builder (changing the remove glyph keeps the name), a removable chip's remove name, the dropdown's clear-part and options-button (trigger part) names, the object navigation bar's back-button name (also its tooltip) and a toolbar folder drawer's close name.
- **Date input:** the segmented input's name resolves from its name prop, the input part's name, the placeholder, the provider date-picker label, then "Date"; today, clear and open-calendar labels are per-instance.
- **Data surfaces:** the data page's action-toolbar name (default "Actions"), the global-search name of data pages and query tables, per-table paginator names and per-column filter labels.
- **Filter names:** the filter panel's name, its search name, the clear-filter and clear-range names, and the range histogram's minimum and maximum slider names; give searches with different purposes different names. The histogram's value formatter supplies each slider's spoken value, and its item-count unit ends each bar's name ("10 - 20: 4 items").
- **Breadcrumbs:** name the trail's navigation.

### Field errors and descriptions

- **Built-in field errors:** every built-in command field joins your described-by ids with a generated, visually hidden errors node and exposes the invalid state as aria-invalid (data-invalid for styling). Do not wire the same error into a second description or announcement.
- **Combo box and number input help and error:** the description and error message render under the control and are associated with it; while invalid, the combo box's error message is also its aria-errormessage.
- **Standalone and group controls:** the application supplies the validation message and references it through described-by; that reference is what assistive technology hears. The invalid flag exposes aria-invalid on the dropdown, the date input group and the tag group's text entry, but on a toggle group it only sets the styling hook.
- **Command dialog validation refusal:** when a submit returns validation results, the dialog announces a problem count and the first message in its polite live region and focuses the first element marked invalid, or the first focusable control inside it. If none is marked invalid, focus returns to the confirm button.
- **Validation announcement builder:** supply your own text from the validation results, for example to translate the summary.

### Dialog focus and dismissal

- **Initial focus: confirm** (default): focuses the confirm button, so a fresh Enter or Space, such as a second press of the opening key, confirms. Avoid it for destructive dialogs that need no input.
- **Initial focus: cancel:** focuses Cancel, otherwise No. It falls back to the title when the button set has no dismissing button, the footer is custom, or there is no footer.
- **Initial focus: content:** focuses the title so nothing is armed and the first Tab walks the content; choose it for read-first dialogs and footerless or custom-footer dialogs. CommandDialog forwards every initial-focus choice.
- **Trap and restore:** modal dialogs trap focus and restore it to the opener on close, in every placement (centered or side sheet).
- **Dismissal paths:** the header close button, Escape and a backdrop click. A combined dismissable flag sets all three; a show-close-button, close-on-Escape or dismiss-on-outside-click setting overrides one. A predefined button set enables all three; a custom footer or no footer disables them, so provide another way out.
- **Busy state:** the content becomes inert and dismissal is blocked. The predefined confirm button stays focusable but disabled while secondary buttons and the X are disabled; a custom footer becomes inert as a whole. Focus that would be stranded on the page body moves to the confirm button, or the title.
- **Closing:** a confirm or cancel callback closes the dialog only by returning true; a combined close callback closes unless it returns false. A dialog shown through the Arc dialog host closes itself; one rendered inline must also be hidden through its visible state.
- **Refusal:** when a confirm is not accepted, focus returns to the confirm button, or to the title if confirm is unavailable or disabled, and a polite live region announces the provider's refusal message.
- **Refusal feedback:** a per-dialog callback replaces the announced text, the focus target or both for one refusal; returning nothing keeps the defaults.
- **Held keys:** the predefined confirm button ignores auto-repeated Enter and Space, so a held key cannot re-confirm after a refusal. A custom footer has no such guard.
- **Steppers:** step headers are an ordered list of buttons, not tabs; the current header is marked as the current step and each panel is labelled by its header. In the stepper dialog, Submit appears only on a valid last step and receives focus when it appears; it has no initial-focus or refusal-feedback choice.
- **Confirmation dialog:** the standard confirmation dialog focuses the confirming button (Ok or Yes), and its X, Escape and backdrop always cancel. For a destructive action that must open on Cancel, render a dialog with initial focus cancel instead.
- **Busy indicator dialog:** focuses its title; the spinner is a status region named by the message, or the title. The user cannot dismiss it, so always close it from code.

### Keyboard models

- **Arrow focus mode** (toolbar and action menubar default): arrow keys and Home/End move focus; each tool keeps its own Tab stop; direction reverses in right-to-left layouts.
- **Single tab stop mode:** the bar's own tools share one Tab stop that follows the arrow keys (the WAI-ARIA toolbar pattern) and returns to the last focused tool, or the first if that one is gone. Added controls, portaled tools and tools with an explicit tab index keep their own Tab stop; a tab index of -1 removes a tool from Tab and arrow navigation.
- **No focus mode:** native Tab only, with no built-in key handling; choose it only when the host owns arrow keys.
- **Toggle state:** a toolbar button given an active state exposes pressed true or false; leave it unset for momentary actions.
- **Toggle group or tabs:** a toggle group is a radio group (arrows move focus, Space or Enter selects); tabs are a tab list (arrows move the selection and the panel follows). Choose by whether the user changes a value or switches panels.
- **Tag group:** arrow keys move between tags; Backspace or Delete removes the focused tag.
- **Number input:** step buttons are out of the Tab order; ArrowUp and ArrowDown step from the input.
- **Combo box:** combobox role with a listbox of options; Up/Down move, Home/End jump, Enter selects, Escape closes, typing filters; disabled options are marked disabled.
- **Dropdown:** a plain single select is a button that opens a listbox; a filtered one is a combobox. Find each by its accessible name in tests, not by assuming one role.
- **Segmented date input:** Left/Right move between segments (visual order in right-to-left locales), Up/Down change the segment with wrap-around, Alt+Down or Alt+Up opens the calendar unless read-only; read-only segments stay focusable.
- **Filter panel:** a non-modal dialog that takes focus on opening (an expanded group's auto-focus search, if any) without trapping it. An unhandled Escape inside it or on its anchor closes it and returns focus to the anchor. Group headers are expand buttons; set the expanded state on your own trigger. Inside a modal dialog it mounts within the dialog so it stays reachable.
- **Filter search auto-focus:** a filter group can focus its search when expanded; a standalone checkbox-list filter can focus its search when shown.
- **Range sliders:** named handles respond to Arrow, Home and End; activating a histogram bar selects its bounds.
- **Breadcrumbs:** the last item is the current page, has no destination and is out of the tab order.
- **Drill-in bars:** the object navigation bar and the schema editor's navigation are native buttons with the current crumb marked; test Tab and activation, not breadcrumb links or an arrow grid.

### Status and announcements

- **Message:** its own live region by default (alert for errors, status otherwise) with a hidden icon. Turn this off inside a region that already announces it.
- **Query tables:** query-bound tables and data pages show a first load as a status row and failure, unsuccessful results and authorization denial as alert rows (denial over failure over loading). A reload keeps the rows and marks the table busy. The empty row means success with no rows. Exception text is never shown. Override the texts per table or through data table messages.
- **Toaster:** a named, polite notification region. Error toasts are alerts, others status. Every dismissible toast, including one with a custom body, has a named close button. Auto-dismiss pauses on hover or keyboard focus; timed toasts stay at least five seconds; zero-duration and loading toasts stay until dismissed. Remove a non-dismissible toast (it has no close button) from code. Redirecting toasts to an application-owned dispatch bypasses the toaster, so that system owns their announcements.
- **Error boundary:** the default fallback is an alert with a neutral English message and a Try again button that remounts the protected section; error text never appears. Supply a fallback (content, or a function receiving the reset action) to translate it, an error callback for diagnostics and a reset callback that clears the cause before remounting.

### Page structure

- **Page landmark:** a page renders a main landmark; turn it off when the application shell already renders main. The data page forwards the same option.
- **Page title:** rendered as a level-1 heading only when shown; otherwise it is not rendered at all, so set the document title and any hidden heading yourself.
- **Command form:** renders a native form, so never nest it in another form or wrap it in a second form landmark. A command dialog already hosts one: inside it, use auto-generated command fields, never an auto-generated command form, whose fields would bind to a separate command.
- **Application-owned:** skip links, heading order, document titles and route-change announcements.

### Visual accessibility

- **Focus ring:** the focus-ring token and its optional inset variant define keyboard-visible focus. Restyle it through the token; never remove it.
- **Theme modes:** the baseline theme adds dark, explicit scheme and forced-colors tuning. A custom palette must keep forced-colors behavior and contrast for every changed pair; see `cratis-components-theme-application`.
- **Target size:** control heights come from the control-height tokens (default 44 CSS px, small 36). The application owns target size: keep pointer targets at least 24 by 24 CSS px (WCAG 2.2 AA) when shrinking tokens, using the small size or packing icon buttons.
- **Responsive layout:** a data table stays a table unless set to show cards below a breakpoint. Each card is a list item pairing column headers with values; an interactive card is a Tab stop that Enter or Space activates; selection stays a named checkbox or radio; first-load and empty messages become a status, failures an alert. All other reflow at narrow widths and high zoom is the application's.
- **Parts and state hooks:** style documented parts and their state data attributes; keep ARIA for assistive technology. Never replace an ARIA attribute with an invented one, and never target renderer class names or internal DOM.

## Verify the screen

1. **Keyboard only:** open each surface from its trigger, Tab through it, use the arrow keys where the catalog says so, dismiss by every enabled path and check where focus lands. Repeat the opening keystroke on a destructive dialog and confirm nothing happens.
2. **Screen reader:** check each control's name, role, state and description. Submit invalid input, correct it and retry; each error must belong to the right field and be announced once.
3. **Every supported locale:** render every built-in surface you use and listen to its text. An untranslated built-in name or a hard-coded single-language name is a defect.
4. **Automated scan:** the library scans only representative surfaces against WCAG 2 A and AA rules, and its stories carry an accessibility check, so run a checker such as axe on your composed screens in each theme. A pass covers only the rules it ran, not keyboard flows, spoken output, focus restoration or conformance. A screenshot review (`cratis-ux-review`) finds visible risks only.
5. **Visual modes:** check focus, hover, disabled and invalid states in light, dark and forced-colors modes, with reduced motion, at high zoom and at a narrow width, and measure the smallest pointer targets.

If a check fails, fix it at the control that owns the behavior: a missing name on the focusable element, an error on the wrong field or a second handler. Do not add an outer label, a duplicate live region or a wrapper key handler.
