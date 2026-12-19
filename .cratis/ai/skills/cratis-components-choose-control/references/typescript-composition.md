<!-- cratis-ai-managed: skills/cratis-components-choose-control/references/typescript-composition.md -->
# Composition examples in TypeScript

## Contents

- Native form fields
- Remote ComboBox search
- ToggleGroup
- ActionMenubar
- Menu
- Badge
- MarkdownEditor
- IconPicker

## Native form fields

These controls post their value through a surrounding `form` by `name`, like native inputs; `Radio` options sharing a `name` form one group, and a `Checkbox`, `Switch` or `Radio` posts its `value` only while checked. Controls outside this set post nothing; submit their state yourself (see Submit owned state in the entry reference).

```tsx
import { Button, Checkbox, IconButton, Radio, Surface, Switch, TextArea, TextInput } from '@cratis/components/Common';

<Surface as="section" aria-label="Notification settings">
    <TextInput name="contactEmail" type="email" aria-label="Contact email" value={email} onChange={setEmail} />
    <TextArea name="notes" aria-label="Notes" value={notes} onChange={setNotes} />
    <Checkbox name="channels" value="email" label="Email" checked={byEmail} onChange={setByEmail} />
    <Radio name="frequency" value="daily" label="Daily" checked={frequency === 'daily'} onChange={() => setFrequency('daily')} />
    <Radio name="frequency" value="weekly" label="Weekly" checked={frequency === 'weekly'} onChange={() => setFrequency('weekly')} />
    <Switch name="enabled" label="Enable notifications" checked={enabled} onChange={setEnabled} />
    <IconButton icon={<span aria-hidden="true">+</span>} aria-label="Add recipient" onClick={addRecipient} />
    <Button label="Save settings" type="submit" />
</Surface>
```

## Remote ComboBox search

`searchOperators` and `createOperator` stand for your application's search query and create command. The search waits 300 ms after the last keystroke, and aborting the previous request on each new draft keeps a slow earlier answer from replacing a newer one. The `action` handler is not awaited by the control, so it tracks its own busy state and failure.

```tsx
import { useEffect, useState } from 'react';
import { ComboBox, type ComboBoxOption } from '@cratis/components/Common';

export function OperatorField({ searchOperators, createOperator }: {
    searchOperators: (text: string, signal: AbortSignal) => Promise<ComboBoxOption[]>;
    createOperator: (name: string) => Promise<ComboBoxOption>;
}) {
    const [operatorId, setOperatorId] = useState<string | null>(null);
    const [draft, setDraft] = useState('');
    const [options, setOptions] = useState<ComboBoxOption[]>([]);
    const [loading, setLoading] = useState(false);
    const [failure, setFailure] = useState<string>();
    const [creating, setCreating] = useState(false);

    useEffect(() => {
        const controller = new AbortController();
        setFailure(undefined);
        const timer = setTimeout(() => {
            setLoading(true);
            searchOperators(draft, controller.signal)
                .then(result => { if (!controller.signal.aborted) setOptions(result); })
                .catch(() => { if (!controller.signal.aborted) setFailure('Operators could not be loaded.'); })
                .finally(() => { if (!controller.signal.aborted) setLoading(false); });
        }, 300);
        return () => { clearTimeout(timer); controller.abort(); };
    }, [draft, searchOperators]);

    const addOperator = async (name: string) => {
        setCreating(true);
        try {
            const created = await createOperator(name);
            setOptions(current => [...current, created]);
            setOperatorId(created.key);
        } catch {
            setFailure('The operator could not be created.');
        } finally {
            setCreating(false);
        }
    };

    return <ComboBox
        aria-label="Operator"
        options={options}
        value={operatorId}
        onChange={setOperatorId}
        inputValue={draft}
        onInputChange={setDraft}
        filter="none"
        loading={loading || creating}
        loadingMessage={creating ? 'Creating…' : 'Searching…'}
        failure={failure}
        emptyMessage="No operators match."
        action={draft ? { label: `Add "${draft}"`, onAction: addOperator } : undefined}
    />;
}
```

## ToggleGroup

```tsx
import { ToggleGroup } from '@cratis/components/Common';

<ToggleGroup
    aria-label="Period"
    options={[
        { value: 'day', label: 'Day' },
        { value: 'week', label: 'Week' },
        { value: 'month', label: 'Month' },
    ]}
    value={period}
    onChange={setPeriod}
/>
```

## ActionMenubar

```tsx
import { ActionMenubar } from '@cratis/components/Common';

<ActionMenubar
    aria-label="Station actions"
    model={[
        { label: 'Add station', command: addStation },
        { label: 'Archive', command: archiveStation, severity: 'warn' },
        { label: 'Remove', command: removeStation, severity: 'danger', disabled: !canRemove },
    ]}
/>
```

## Menu

Row actions. Spread the trigger props onto the element that opens the menu. In a table whose rows select or respond to a click, a click on the trigger or on an item also reaches the row, so stop it at an element around the whole `Menu`; that leaves the trigger's own handler in place. `RowActions`, `onRename` and `onRemove` are illustrative.

```tsx
import { Button } from '@cratis/components/Common';
import { Menu, MenuItem } from '@cratis/components/Menu';

export function RowActions({ onRename, onRemove }: { onRename: () => void; onRemove: () => void }) {
    return (
        <span onClick={event => event.stopPropagation()}>
            <Menu label="Row actions" align="end" trigger={props => <Button {...props}>Actions</Button>}>
                {() => <>
                    <MenuItem onSelect={onRename}>Rename</MenuItem>
                    <MenuItem onSelect={onRemove}>Remove</MenuItem>
                </>}
            </Menu>
        </span>
    );
}
```

A small form: set `role="dialog"`, use ordinary inputs and buttons, read the named input on submit, and close from your handler. `RenameAction`, `name` and `onRename` are illustrative.

```tsx
export function RenameAction({ name, onRename }: { name: string; onRename: (name: string) => void }) {
    return (
        <Menu label="Rename" role="dialog" width={260} trigger={props => <Button {...props}>Rename</Button>}>
            {close => (
                <form onSubmit={event => {
                    event.preventDefault();
                    onRename(String(new FormData(event.currentTarget).get('name')));
                    close();
                }}>
                    <input name="name" aria-label="Name" defaultValue={name} />
                    <button type="submit">Save</button>
                </form>
            )}
        </Menu>
    );
}
```

Host-controlled: hold `const [open, setOpen] = useState(false)` and pass `open={open} onOpenChange={setOpen}`.

Types from `@cratis/components/Menu`: `MenuProps`, `MenuItemProps`, `MenuTriggerProps`, `MenuRole` (`'menu' | 'dialog'`), `MenuSide` (`'below' | 'right'`), `MenuAlign` (`'start' | 'end'`) and `CloseMenu` (`(restoreFocus?: boolean) => void`). The area stylesheet is `@cratis/components/Menu/styles`. Behaviour is in the neutral [Menu](menu.md) reference.

## Badge

```tsx
import { Badge } from '@cratis/components/Display';

<Badge value={unreadCount} severity="info" />
```

## MarkdownEditor

`searchIssues` stands for your search; choosing a suggestion inserts only its `insertText`.

```tsx
import { useState, type ReactNode } from 'react';
import { MarkdownEditor } from '@cratis/components/MarkdownEditor';

type Issue = { id: string; number: number; title: string };

export function DescriptionEditor({ renderMarkdown, searchIssues }: {
    renderMarkdown: (markdown: string) => ReactNode;
    searchIssues: (query: string, signal: AbortSignal) => Promise<Issue[]>;
}) {
    const [description, setDescription] = useState('');
    return <MarkdownEditor
        aria-label="Description"
        value={description}
        onChange={setDescription}
        renderPreview={renderMarkdown}
        completions={[{
            trigger: '#',
            label: 'Issues',
            suggest: async (query, { signal }) => (await searchIssues(query, signal))
                .map(issue => ({ id: issue.id, label: issue.title, insertText: `#${issue.number}` })),
        }]}
    />;
}
```

## IconPicker

```tsx
import { useState } from 'react';
import { IconPicker, type IconPickerCatalog, type IconPickerValue } from '@cratis/components/IconPicker';

export function ToolbarIconField({ catalog }: { catalog: IconPickerCatalog }) {
    const [icon, setIcon] = useState<IconPickerValue | null>(null);
    return <IconPicker value={icon} onChange={setIcon} catalog={catalog} aria-label="Toolbar icon" />;
}
```
