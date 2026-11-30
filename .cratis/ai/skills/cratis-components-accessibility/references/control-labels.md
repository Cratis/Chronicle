<!-- cratis-ai-managed: skills/cratis-components-accessibility/references/control-labels.md -->
# Localize control and action names

Set shared messages in `CratisComponentsProvider`'s `value.messages`; supply a component's documented label prop to override it for one instance. Unset messages can fall back to English. This is not a guarantee that every string in every component uses provider messages. Verify the spoken name and description of the actual control in each supported locale.

| Component | Prop | Provider message |
| --- | --- | --- |
| `Dialog` / `CommandDialog` | `closeAriaLabel`; `okLabel`, `cancelLabel`, `yesLabel`, `noLabel` | `messages.dialog` (`ok`, `cancel`, `yes`, `no`, `close`) |
| `CommandStepper` / `StepperCommandDialog` | `nextLabel`, `previousLabel`, `okLabel` (submit) | `messages.stepper` (`next`, `previous`, `submit`) |
| `StepperCommandDialog` | `cancelLabel` (footer Cancel when `showCancel` is enabled) | `messages.dialog.cancel` |
| `DataPage` (action toolbar) | `actionsAriaLabel` | — |
| `DataPage` (search and paginator) | `globalSearchAriaLabel`, `paginatorAriaLabels` | `messages.dataTable`, `messages.paginator` |
| `DataTableForQuery` / `DataTableForObservableQuery` | `paginatorAriaLabels` | `messages.paginator` (`navigation`, `first`, `previous`, `next`, `last`) |
| `Column` (filter menu) | `filterLabels` — match mode, clear, apply, true, false | `messages.columnFilter` |
| `Toaster` | `dismissAriaLabel`, `regionAriaLabel` | `messages.notifications` (`dismiss`, `region`) |
| `Dropdown` | `aria-label`, `aria-labelledby`, `aria-describedby` | `messages.dropdown` (`showOptions`, `clearSelection`) |
| `DatePickerInput` | `aria-label` / `aria-labelledby` for the segmented group; `todayLabel`, `clearLabel`, `openCalendarLabel` | `messages.datePicker` (`today`, `clear`, `openCalendar`, `previousMonth`, `nextMonth`, `label`) |
| `CalendarField` | `title` or `aria-label` for the group; `openCalendarLabel` for the trigger | `messages.datePicker` for calendar controls |
| Built-in CommandForm fields | `aria-label` (falls back to the field `title`), `aria-describedby`, `id` | — |
| `SchemaEditor` | `labels` | — |
| `ObjectNavigationalBar` | `backLabel` — tooltip **and** accessible name | — |
| `ToolbarButton` | `title` — required; the accessible name and the tooltip | — |
| `Toolbar` | `aria-label`, `aria-labelledby` | `messages.toolbar` (`label`, default `'Tools'`) |
| `ToolbarFolder` drawer | `closeLabel` | `messages.toolbar.closeDrawer` |
| `FilterPanel` | `aria-label`, `searchAriaLabel` | `messages.filter` (`label`, `searchAriaLabel`) |
| `ToolbarFanOutItem` / `ToolbarFolder` | `tooltip` / `title` — required | — |
| `RatingField` | `starAriaLabel` | — |
| `ChipsField` | `removeAriaLabel` | — |

Use `aria-labelledby` to point to a visible label when the component exposes it. Keep presentation changes in `pt`; only supply semantic attributes through a part when its API documents that use. For example, `Dropdown` supports `pt.clear['aria-label']` for the clear action. Avoid competing names or roles on wrapper and control.
