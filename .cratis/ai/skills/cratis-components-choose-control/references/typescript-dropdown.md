<!-- cratis-ai-managed: skills/cratis-components-choose-control/references/typescript-dropdown.md -->
# Dropdown in TypeScript

Import `Dropdown` and `DropdownProps` from `@cratis/components/Dropdown`. It accepts only its listed props and takes no ref.

- `Dropdown<T>`: `value?: T` and `onChange?: ChangeHandler<T>`, where `T` is the stored option value, or an array of them with `multiple`. Type the state to include `null` when `showClear` is set on a single selection.
- `options?: unknown[]`: primitives, or objects whose `label` and `value` fields are detected; `optionLabel?: string` and `optionValue?: string` name other fields.
- `filter?: boolean`, `filterPlaceholder?: string`, `multiple?: boolean`, `showClear?: boolean`, `placeholder?: string`, `invalid?: boolean`, `disabled?: boolean`, `id?: string`, `name?: string`, `tabIndex?: number`, and `aria-label`, `aria-labelledby`, `aria-describedby` strings. There is no `readOnly`.
- `name` posts an internal option key (for `multiple` without `filter`, one per selected option), never your option values; submit `value` from state instead.
- `onBlur?: FocusEventHandler<HTMLElement>`; `className` and `style?: CSSProperties` apply to the outer wrapper.
- `pt?: DropdownParts`: `root`, `trigger`, `value`, `clear`, `indicator`, `popover`, `listbox`, `option`, `filter`, `multiple`. `pt.trigger['aria-label']` and `pt.clear['aria-label']` rename those actions for one field.
- Legacy aliases still compile; write the current name instead: `inputId` → `id`, `panelClassName` → `pt.popover`, `ariaLabel`/`ariaLabelledBy`/`ariaDescribedBy` → `aria-label`/`aria-labelledby`/`aria-describedby`, `ariaInvalid` → `invalid`, `pt.input`/`pt.select` → `pt.trigger`. `ptOptions` and `unstyled` are ignored.

```tsx
import { useState } from 'react';
import { Dropdown } from '@cratis/components/Dropdown';

const units = [{ label: 'Metres', value: 'm' }, { label: 'Feet', value: 'ft' }];

export function UnitFields() {
    const [unit, setUnit] = useState<string | null>(null);
    const [shown, setShown] = useState<string[]>([]);
    return <>
        <Dropdown value={unit} onChange={setUnit} options={units} showClear aria-label="Unit" />
        <Dropdown value={shown} onChange={setShown} options={units} multiple filter aria-label="Shown units" />
    </>;
}
```
