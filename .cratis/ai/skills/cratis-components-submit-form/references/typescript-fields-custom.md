<!-- cratis-ai-managed: skills/cratis-components-submit-form/references/typescript-fields-custom.md -->
# Nested data, custom fields and generated forms in TypeScript


## Nested data

A field binds exactly one top-level command property. The binding reads the accessor's first member, so `c => c.address.street` binds `address`, and `fieldName` is used as a literal key, so `fieldName="address.street"` reads and writes a property of that literal name. Neither reaches the nested value.

- Use `fieldName` only when the accessor is a computed lookup of a top-level property, such as `c => c[descriptor.name]` in a generic form.
- For an object-valued property, bind the top-level property with a custom field that edits the object as a unit and reports a new object on every change (see Custom fields), or flatten the command into top-level properties.

## Custom fields

Wrap an input with `asCommandFormField` from `@cratis/arc.react/commands`. The wrapped component receives `id`, `value`, `onChange`, `onBlur`, `invalid`, `required` and `errors`; forward `id` to the focusable control so the title labels it.

```tsx
import { useId, type ChangeEvent } from 'react';
import { asCommandFormField, type WrappedFieldProps } from '@cratis/arc.react/commands';

interface PostalCodeInputProps extends WrappedFieldProps<string> { placeholder?: string; }

export const PostalCodeField = asCommandFormField<PostalCodeInputProps>(
    function PostalCodeInput(props: PostalCodeInputProps) {
        const generatedId = useId();
        return <input id={props.id ?? generatedId} value={props.value ?? ''} onChange={props.onChange}
            onBlur={props.onBlur} required={props.required} aria-invalid={props.invalid}
            placeholder={props.placeholder} />;
    },
    { defaultValue: '', extractValue: event => (event as ChangeEvent<HTMLInputElement>).target.value },
);
```

Use it as `<PostalCodeField<UpdateSite> value={site => site.postalCode} title="Postal code" />`. `defaultValue` is only what an untouched control shows; it does not initialize the command. Omit `extractValue` when `onChange` already reports the value. Set `groupRole: 'group'` or `'radiogroup'` in the config for a control made of several inputs; the title then names the group.

An object-valued property gets one field that edits the whole object:

```tsx
type AddressInputProps = WrappedFieldProps<PostalAddress>;

export const AddressField = asCommandFormField<AddressInputProps>(
    function AddressInput({ value, onChange, onBlur }: AddressInputProps) {
        const update = (part: Partial<PostalAddress>) => onChange({ ...value, ...part });
        return <div onBlur={onBlur}>
            <input aria-label="Street" value={value?.street ?? ''} onChange={e => update({ street: e.target.value })} />
            <input aria-label="City" value={value?.city ?? ''} onChange={e => update({ city: e.target.value })} />
        </div>;
    },
    { defaultValue: { street: '', city: '' }, groupRole: 'group' },
);
```

Use it as `<AddressField<RegisterSite> value={site => site.address} title="Address" />`.

Fields made with `asCommandFormField` already bind wherever they render, including inside your own layout components. `withCommandFormFieldBinding` is only for a hand-written field component that consumes the injected field props without `asCommandFormField`.

## Generated forms

`AutoCommandForm` renders a whole form with one field per supported property; `AutoCommandFields` adds the generated fields inside an existing container:

```tsx
<AutoCommandForm<UpdateSite> command={UpdateSite} exclude={['siteId']} initialValues={{ siteId }}
    footer={<button type="submit">Save</button>} />

<CommandDialog<UpdateSite> command={UpdateSite} title="Edit site" initialValues={{ siteId }}>
    <AutoCommandFields<UpdateSite> exclude={['siteId']} />
</CommandDialog>
```

Generated titles come from property names. Register a provider once at startup to change which field a type gets; the newest registration wins:

```tsx
import { Guid } from '@cratis/fundamentals';
import { GuidField, registerFieldTypeProvider } from '@cratis/components/CommandForm';

registerFieldTypeProvider({ canHandle: property => property.type === Guid, component: GuidField });
```

`resolveFieldTypeProvider` returns the provider a property would get; `clearFieldTypeProviders` also removes the built-in defaults and is for tests.
