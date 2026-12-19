<!-- cratis-ai-managed: skills/cratis-components-edit-schema-data/references/typescript-composition.md -->
# Composition examples

## Contents

- Tree layout
- Controlled tree
- Configuration registry
- Ordered items
- Property controls
- Pick a component
- Make a component pickable

## Tree layout

The editor owns the tree and reports the whole schema after each edit; concepts appear as extra types. Its default name for a new property counts every property in the tree and is not checked against siblings, so after a delete a new `property2` can share a name with an existing one, and the reported schema then holds only the new property. Rename new properties before relying on the schema, or use the controlled tree below when users delete and add freely.

```tsx
import { useState } from 'react';
import { PropertyType, SchemaEditor, type JsonSchema, type PropertyConcept } from '@cratis/components/SchemaEditor';

const concepts: PropertyConcept[] = [{ name: 'EmailAddress', type: PropertyType.String }];

export function CustomerSchema({ initial }: { initial: JsonSchema }) {
    const [schema, setSchema] = useState(initial);

    return <SchemaEditor layout='tree' schema={schema} concepts={concepts} allowRequired onChange={setSchema} />;
}
```

## Controlled tree

The host applies every edit; put side effects (for example dropping the mappings of a removed property) next to the helper call. `addProperty` and `addChildProperty` name the new property `property` or `nested` followed by `existingCount + 1` without checking its siblings, so `unusedCount` passes the first count whose names are free at that level. A property added with a concept already gets a sibling-unique name.

```tsx
import { useState } from 'react';
import {
    SchemaEditor, addChildProperty, addProperty, changePropertyType, findPropertyById, jsonSchemaToProperties,
    propertiesToJsonSchema, removeProperty, renameProperty, setRequiredProperty,
    type JsonSchema, type Property,
} from '@cratis/components/SchemaEditor';

const unusedCount = (siblings: Property[]) => {
    const taken = new Set(siblings.map(sibling => sibling.name));
    let count = siblings.length;
    while (taken.has(`property${count + 1}`) || taken.has(`nested${count + 1}`)) count++;
    return count;
};

export function MappedSchema({ initial, onSchema }: { initial: JsonSchema; onSchema: (schema: JsonSchema) => void }) {
    const [properties, setProperties] = useState<Property[]>(() => jsonSchemaToProperties(initial));
    const apply = (next: Property[]) => {
        setProperties(next);
        onSchema(propertiesToJsonSchema(next, initial));
    };
    const childrenOf = (parentId: string) => findPropertyById(properties, parentId)?.children ?? [];

    return (
        <SchemaEditor
            layout='tree'
            properties={properties}
            onAddProperty={(type, concept) => apply(addProperty(properties, type, unusedCount(properties), concept))}
            onAddChildProperty={(parentId, type, concept) =>
                apply(addChildProperty(properties, parentId, type, unusedCount(childrenOf(parentId)), concept))}
            onDeleteProperty={(id) => apply(removeProperty(properties, id))}
            onRenameProperty={(id, name) => apply(renameProperty(properties, id, name))}
            onChangePropertyType={(id, type, concept) => apply(changePropertyType(properties, id, type, concept))}
            onSetRequiredProperty={(id, isRequired) => apply(setRequiredProperty(properties, id, isRequired))}
        />
    );
}
```

## Configuration registry

One registered editor for `navigation`; every other component type falls back to generic controls.

```tsx
import {
    ConfigurationEditor, ConfigurationEditorProvider, OrderedItemEditor, PropertyControls,
    type ConfigurationEditorMap, type ConfigurationEditorRenderer, type OrderedItem,
    type OrderedItemCapabilities, type PropertyGroup,
} from '@cratis/components/ConfigurationEditor';

interface MenuConfiguration { items: OrderedItem[] }
interface MenuContext { capabilities: OrderedItemCapabilities }

const lockedDown: OrderedItemCapabilities = { add: false, remove: false, reorder: false, fields: { label: 'readonly' } };

const menuEditor: ConfigurationEditorRenderer<MenuConfiguration, MenuContext> = ({ value, onChange, readOnly, context }) => (
    <OrderedItemEditor
        aria-label='Menu'
        items={value.items}
        capabilities={readOnly ? lockedDown : context?.capabilities ?? lockedDown}
        onChange={(proposal) => onChange({ ...value, items: [...proposal.items] })}
    />
);

const editors: ConfigurationEditorMap = { navigation: menuEditor as never };

interface SettingsPanelProps {
    type: string;
    configuration: Record<string, unknown>;
    capabilities: OrderedItemCapabilities;
    groups: PropertyGroup[];
    save: (configuration: Readonly<Record<string, unknown>>) => void;
}

export function SettingsPanel({ type, configuration, capabilities, groups, save }: SettingsPanelProps) {
    return (
        <ConfigurationEditorProvider editors={editors}>
            <ConfigurationEditor
                componentType={type}
                value={configuration}
                onChange={save}
                context={{ capabilities }}
                fallback={
                    <PropertyControls aria-label='Settings' groups={groups} values={configuration}
                        onChange={(proposal) => save(proposal.values)} />
                }
            />
        </ConfigurationEditorProvider>
    );
}
```

## Ordered items

```tsx
import { useState } from 'react';
import { OrderedItemEditor, type OrderedItem, type OrderedItemCapabilities } from '@cratis/components/ConfigurationEditor';

const home: OrderedItem = { id: 'home', label: 'Home', destination: 'overview' };

const capabilities: OrderedItemCapabilities = {
    add: true,
    remove: true,
    reorder: true,
    fields: { label: 'editable', icon: 'editable', destination: 'editable' },
};

export function NavigationConfiguration() {
    const [items, setItems] = useState<OrderedItem[]>([
        { id: 'page-a', label: 'Page A' },
        { id: 'page-b', label: 'Page B' },
    ]);

    return (
        <OrderedItemEditor
            aria-label='Navigation'
            items={items}
            fixedItems={[home]}
            capabilities={capabilities}
            destinations={[{ id: 'overview', label: 'Overview' }]}
            createItem={() => ({ id: crypto.randomUUID(), label: 'New page' })}
            onChange={(proposal) => setItems([...proposal.items])}
        />
    );
}
```

## Property controls

```tsx
import { useState } from 'react';
import { PropertyControls, type PropertyGroup } from '@cratis/components/ConfigurationEditor';

const flow: PropertyGroup = {
    id: 'flow',
    title: 'Flow',
    properties: [
        { kind: 'number', name: 'gap', label: 'Gap', min: 0, max: 64, step: 4, unit: 'px' },
        {
            kind: 'choice',
            name: 'align',
            label: 'Alignment',
            options: [
                { value: 'start', label: 'Start' },
                { value: 'center', label: 'Center' },
            ],
        },
        { kind: 'boolean', name: 'grow', label: 'Grow to fill the space' },
    ],
};

export function FlowSettings() {
    const [values, setValues] = useState<Record<string, unknown>>({ gap: 8 });

    return (
        <PropertyControls
            aria-label='Layout settings'
            groups={[flow]}
            values={values}
            onChange={(proposal) => setValues({ ...proposal.values })}
        />
    );
}
```

## Pick a component

Pick, preview presentation edits live, and hand the proposal to the host; nothing is saved here. The Stop picking button carries `data-cratis-picker-ignore`, so clicking it cancels instead of being picked.

```tsx
import { useState } from 'react';
import {
    PresentationPropertyEditor, useComponentPicker, type PickedComponent, type PresentationChange,
} from '@cratis/components/ComponentPicker';

export function PresentationInspector({ propose }: { propose: (picked: PickedComponent, changes: PresentationChange[]) => void }) {
    const { start, cancel, picker, isPicking } = useComponentPicker({ resolve: () => ({ screen: 'orders' }) });
    const [picked, setPicked] = useState<PickedComponent | null>(null);
    const [changes, setChanges] = useState<PresentationChange[]>([]);

    return (
        <>
            <button type='button' disabled={isPicking} onClick={async () => { setChanges([]); setPicked(await start()); }}>
                Pick a component
            </button>
            {isPicking && <button type='button' data-cratis-picker-ignore onClick={cancel}>Stop picking</button>}
            {picked && <PresentationPropertyEditor picked={picked} preview onChange={setChanges} />}
            <button type='button' disabled={!picked || changes.length === 0} onClick={() => picked && propose(picked, changes)}>
                Propose changes
            </button>
            {picker}
        </>
    );
}
```

## Make a component pickable

```tsx
import { describeComponent, useComponentPresentation } from '@cratis/components/ComponentPicker';

interface NoticeProps { headline: string; emphasis?: 'low' | 'high' }

const noticeDescriptor = describeComponent<NoticeProps>('Notice', [
    { name: 'headline', label: 'Headline', type: 'string' },
    { name: 'emphasis', label: 'Emphasis', type: 'enum', values: ['low', 'high'], defaultValue: 'low' },
]);

export function Notice(incoming: NoticeProps) {
    const [props, marker] = useComponentPresentation(noticeDescriptor, incoming);
    return <section {...marker} data-emphasis={props.emphasis}>{props.headline}</section>;
}
```
