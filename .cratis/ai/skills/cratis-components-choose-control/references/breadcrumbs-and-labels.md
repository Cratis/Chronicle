<!-- cratis-ai-managed: skills/cratis-components-choose-control/references/breadcrumbs-and-labels.md -->
# Breadcrumbs and field names

## Breadcrumb routing

The application builds the trail for the current route, outermost page first; `Breadcrumbs` does not discover the hierarchy. Give each earlier item an `href`. The last item is always the current page: it is marked as current, has no destination and is out of the tab order, even when it has an `href`.

For client-side navigation, configure the router in the `CratisComponentsProvider` value (see `cratis-components-theme-application`) and keep plain `href` items; there is no router prop on `Breadcrumbs`. Ordinary same-origin activations then use that router, while modified clicks, middle clicks and external links keep browser handling. Without provider routing, links navigate natively.

Do not write `onNavigate`: it is a legacy press callback that runs in addition to `href` navigation, so navigating from it navigates twice.

Done when an intermediate crumb navigates by keyboard and by pointer, and the current page cannot navigate to itself.

## Naming a field

A name on a surrounding element is not the editable field's name, so assistive technology announces the field without one. Put the name on the control itself:

- **A labelable element** — `TextInput`, `TextArea`, `NumericInput`, `NumberInput`, `ComboBox`, `Dropdown`, `MarkdownEditor` (its writing area), `IconPicker` (its trigger), `Checkbox`, `Switch`, `Radio`: a visible label whose target is the control's `id`, or the control's own `label` prop for the boolean controls.
- **A group** — `DatePickerInput` (its `id` lands on the segment group), `ToggleGroup`, `Tabs`, `TagGroup` (its `id` lands on the entry field only): a label element cannot name a group, so give the visible label an id and pass it as `aria-labelledby`.
- **No visible label** — `aria-label` on the control. On `DatePickerInput` it names the whole segment group; its `placeholder` is only a fallback name.

Then find the field by that name, type a value and clear it; the handler receives the value and then `null` (an empty list for lists). For descriptions, error messages and invalid or disabled state, use `cratis-components-accessibility`.
