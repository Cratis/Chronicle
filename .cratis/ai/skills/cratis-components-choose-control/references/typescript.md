<!-- cratis-ai-managed: skills/cratis-components-choose-control/references/typescript.md -->
# Choose and bind a control in TypeScript

Cratis Components ships only for React. Names such as `StationFields`, `price` and `operatorId` are illustrative.

## Imports

- Controls come from their subpath: `@cratis/components/Common`, `@cratis/components/Dropdown`, `@cratis/components/Display`, `@cratis/components/Menu`, `@cratis/components/MarkdownEditor`, `@cratis/components/IconPicker`. Each subpath also exports the props, option, part, label, enum and helper types of its controls.
- `CratisComponentsProvider` comes from `@cratis/components`; `ChangeHandler` and `ChangeMeta` come from `@cratis/components/types`.
- Styles: in the application's CSS entry file, `@import '@cratis/components/tokens';` then `@import '@cratis/components/styles';` once, or `@cratis/components/styles/base` plus each used area's `@cratis/components/<Area>/styles`. Import them from CSS, not from TypeScript; the full entry is in `cratis-components-theme-application`.

## Bind controlled state

1. In the feature slice (for example `Features/Stations/StationFields.tsx`), keep `number | null` for a price, `Date | null` for an opening date and `string | null` for an operator's option key.
2. Bind `value` and `onChange` to the same state; a `useState` setter is a valid `onChange`.
3. Name each control: `htmlFor` on a visible label for a control with an input-like `id`; `aria-labelledby` for `DatePickerInput`, whose `id` sits on a segment group a `<label>` cannot name.
4. Pass `formatLocale` to `NumberInput` or `DatePickerInput` to override the format for one field. Without a field override, they use the provider's `formatLocale` or its UI locale (`en-US` by default). When the app follows the browser, set `locale: navigator.language` in the provider `value` on the client, not on each field. Set `maximumFractionDigits` to suit the domain value.

```tsx
import { useState } from 'react';
import { ComboBox, DatePickerInput, NumberInput, type ComboBoxOption } from '@cratis/components/Common';

export function StationFields({ operators }: { operators: ComboBoxOption[] }) {
    const [price, setPrice] = useState<number | null>(null);
    const [openingDate, setOpeningDate] = useState<Date | null>(null);
    const [operatorId, setOperatorId] = useState<string | null>(null);
    return <>
        <label htmlFor="station-price">Price</label>
        <NumberInput id="station-price" value={price} onChange={setPrice} maximumFractionDigits={2} />
        <span id="station-opening-date">Opening date</span>
        <DatePickerInput aria-labelledby="station-opening-date" value={openingDate} onChange={setOpeningDate} />
        <ComboBox options={operators} value={operatorId} onChange={setOperatorId} aria-label="Operator" />
    </>;
}
```

Store the `ComboBox` key, not the label: two options may share a label. For a free-text name, use `<TextInput aria-label="Operator name" value={name} onChange={setName} />` with string state. Read prices and dates from `onChange`, never from formatted text.

Verify by finding each control by its name, setting a value with the keyboard, then clearing it: the state receives the value, then `null` (for `NumberInput`, after Tab or Enter commits).

## Submit owned state

Change payloads are semantic values; `FormData` is not. `DatePickerInput`, `ToggleGroup`, `TagGroup`, `MarkdownEditor` and `IconPicker` add nothing to it, `Dropdown` adds an internal option key, and `NumberInput` withholds its value while a normalization it requested is not yet accepted. Build the request from state in the submit handler (`saveStation` stands for your command call):

```tsx
<form onSubmit={event => {
    event.preventDefault();
    void saveStation({ price, openingDate, operatorId });
}}>
```

When a plain HTML form post must carry such a value, serialize it yourself, for example `<input type="hidden" name="openingDate" value={openingDate?.toISOString() ?? ''} />`.

## Topic references

- [Common controls](typescript-common.md): props types, required props, refs, parts and native attribute pass-through for text, number, date, choice, action and structure controls.
- [Dropdown](typescript-dropdown.md): the generic `Dropdown<T>` contract and its legacy aliases.
- [Display components](typescript-display.md): status and loading component props.
- [MarkdownEditor](typescript-markdowneditor.md): editor, completion, part, label and formatting types.
- [IconPicker](typescript-iconpicker.md): value, catalog, part, label and helper types.
- [Composition examples](typescript-composition.md): native form fields, remote `ComboBox` search, `ToggleGroup`, `ActionMenubar`, `Menu`, `Badge`, `MarkdownEditor` and `IconPicker`.

## When it goes off the usual path

- **The first outside click must also activate the control it lands on:** pass `isNonModal` to `DatePickerInput`. Otherwise keep the default: the first click only dismisses the calendar.
- **A controlled `NumberInput` value breaks its own precision or bounds:** the control reports the normalized number once through `onChange`; store it, or the field keeps showing the original and posts no named value.

## Related skills

`cratis-components-submit-form` for command-bound fields; `cratis-components-theme-application` for the provider, locale and router.
