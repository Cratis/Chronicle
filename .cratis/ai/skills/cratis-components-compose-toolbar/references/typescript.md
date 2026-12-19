<!-- cratis-ai-managed: skills/cratis-components-compose-toolbar/references/typescript.md -->
# Toolbar in TypeScript (React)

## Contents

- Imports and styles
- Default palette
- Horizontal palette
- Mode-dependent tools
- Topic references

## Imports and styles

The toolbar is a React component family from the `@cratis/components` package, which expects `react` and `react-dom` in the frontend. Every component, the `ToolbarFocusMode` enum and the `useToolbarSlot` hook come from one subpath. The prop, part and item types are type-only exports.

```tsx
import { Toolbar, ToolbarButton, ToolbarGroup, ToolbarFocusMode } from '@cratis/components/Toolbar';
import type { ToolbarDrawerItem } from '@cratis/components/Toolbar';
```

Load the styles once in the application's root stylesheet:

```css
@import '@cratis/components/tokens';
@import '@cratis/components/styles';
@import '@cratis/components/theme'; /* optional baseline look */
```

With per-area loading, replace the aggregate line with `@cratis/components/styles/base` followed by `@cratis/components/Toolbar/styles`.

Tool, mode and slot names below (Select, Draw, `editor-tools`) are illustrative. Later snippets omit imports; everything comes from `@cratis/components/Toolbar`.

## Default palette

Keep the selected tool in application state where the canvas also reads it. It is local here for brevity.

```tsx
import { useState } from 'react';
import { Toolbar, ToolbarButton, ToolbarGroup } from '@cratis/components/Toolbar';

type EditorTool = 'select' | 'draw';

export const EditorTools = ({ onUndo }: { onUndo: () => void }) => {
    const [tool, setTool] = useState<EditorTool>('select');

    return (
        <Toolbar aria-label='Editor tools'>
            <ToolbarGroup>
                <ToolbarButton
                    icon={<span aria-hidden='true'>↖</span>}
                    title='Select'
                    active={tool === 'select'}
                    onClick={() => setTool('select')}
                />
                <ToolbarButton
                    icon={<span aria-hidden='true'>✎</span>}
                    title='Draw'
                    active={tool === 'draw'}
                    onClick={() => setTool('draw')}
                />
            </ToolbarGroup>
            <ToolbarGroup>
                <ToolbarButton icon={<span aria-hidden='true'>↶</span>} title='Undo' onClick={onUndo} />
            </ToolbarGroup>
        </Toolbar>
    );
};
```

- `icon` takes any React node; hide a decorative one with `aria-hidden`. A string is used as a complete icon-font class that you load yourself.
- A live value replaces the icon with `text`: ``<ToolbarButton text={`${zoom}%`} title='Zoom' onClick={resetZoom} />``.
- Disable a tool through its root part: `pt={{ root: { disabled: !canUndo } }}`.
- One Tab stop for the whole palette, when no drawer holds disabled items whose reasons keyboard users must reach: `<Toolbar aria-label='Editor tools' focusMode={ToolbarFocusMode.SingleTabStop}>`.

## Horizontal palette

Nothing inherits the toolbar's orientation or a tooltip position, so set them on every nested group, separator, section and layout, and on every trigger.

```tsx
<Toolbar orientation='horizontal' aria-label='View tools'>
    <ToolbarButton icon={<span aria-hidden='true'>⊕</span>} title='Zoom in' tooltipPosition='bottom' onClick={zoomIn} />
    <ToolbarButton icon={<span aria-hidden='true'>⊖</span>} title='Zoom out' tooltipPosition='bottom' onClick={zoomOut} />
    <ToolbarSeparator orientation='horizontal' />
    <ToolbarButton icon={<span aria-hidden='true'>⛶</span>} title='Fit to screen' tooltipPosition='bottom' onClick={fit} />
</Toolbar>
```

With groups instead of separators, write `<ToolbarGroup orientation='horizontal'>` for each one.

## Mode-dependent tools

Shared tools stay outside the section. Each `ToolbarContext` must be a direct child of the `ToolbarSection`.

```tsx
type EditorMode = 'draw' | 'review';

<Toolbar aria-label='Editor tools'>
    <ToolbarButton icon={<span aria-hidden='true'>↖</span>} title='Select' active={tool === 'select'} onClick={selectTool} />
    <ToolbarSeparator />
    <ToolbarSection activeContext={mode}>
        <ToolbarContext name='draw'>
            <ToolbarButton icon={<span aria-hidden='true'>▭</span>} title='Rectangle' onClick={addRectangle} />
            <ToolbarButton icon={<span aria-hidden='true'>╱</span>} title='Line' onClick={addLine} />
        </ToolbarContext>
        <ToolbarContext name='review'>
            <ToolbarButton icon={<span aria-hidden='true'>✉</span>} title='Comment' onClick={addComment} />
        </ToolbarContext>
    </ToolbarSection>
</Toolbar>
```

The section never moves focus. When a mode change can hide the focused tool (for example a shortcut, or a tool inside the outgoing context), move focus to a control that stays visible, such as your mode switcher:

```tsx
const modeSwitcherRef = useRef<HTMLButtonElement>(null);

const changeMode = (next: EditorMode) => {
    const focusWasInOutgoing = !!document.activeElement?.closest(
        `[data-cratis-part='toolbar-context'][data-context-name='${mode}']`,
    );
    setMode(next);
    if (focusWasInOutgoing) modeSwitcherRef.current?.focus();
};
```

## Topic references

- [Composition](typescript-composition.md): folders, fan-outs, the drawer catalogue, drag and drop with a drop surface, slots, layout regions and a custom slot host.
- [Props](typescript-toolbar.md): every prop with its TypeScript type, per component, and the element behind each `pt` part.
