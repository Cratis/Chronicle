---
name: cratis-components-compose-toolbar
description: Use when grouping screen actions in a keyboard-navigable toolbar or changing the available tools by mode. Not for row actions on a list (use cratis-components-display-list).
compatibility: Requires react and @cratis/components.
---
<!-- cratis-ai-managed: skills/cratis-components-compose-toolbar/SKILL.md -->

# Compose a toolbar for screen actions

Use a stable group of `ToolbarButton`s inside `Toolbar` from `@cratis/components/Toolbar`. Render it inside the app's `CratisComponentsProvider`. Supply a `title` for each button's accessible name and tooltip, `text` when it needs a visible label, and `onClick` for the action.

```tsx
import { Toolbar, ToolbarButton } from '@cratis/components/Toolbar';

export const ShelfTools = ({ draw }: { draw: () => void }) => (
    <Toolbar aria-label="Shelf tools">
        <ToolbarButton text="Shelf" title="Draw shelf" onClick={draw} />
    </Toolbar>
);
```

Tab to the tool and activate it; the host should draw one shelf. With several tools, verify that each is a Tab stop and arrow keys move along the toolbar. Choose this when the toolbar's built-in tools should share one Tab stop: set `focusMode={ToolbarFocusMode.SingleTabStop}`; import the enum from the same entry point. Keep `active` for toggles, not momentary actions. If the host must handle arrow keys itself, use the `cratis-components-accessibility` skill (installed with `cratis/components`), then read its focus and announcements reference.

## Choose this when changing modes changes the available tools

Import `ToolbarSection` and `ToolbarContext` from the same entry point. Put mode-specific tools in a section, leaving shared tools outside it:

```tsx
<ToolbarSection activeContext={mode}>
    <ToolbarContext name="draw"><ToolbarButton text="Shelf" title="Draw shelf" onClick={draw} /></ToolbarContext>
    <ToolbarContext name="review"><ToolbarButton text="Note" title="Add note" onClick={annotate} /></ToolbarContext>
</ToolbarSection>
```

Switch between `draw` and `review`; only the active tools should be reachable. If no tools appear, check that `activeContext` matches a context name. An inactive context stays mounted, hidden and inert. Reset drafts from the host if needed, and if a change hides the focused tool, move focus to a visible control such as the mode switcher.

For tools contributed from another subtree or selected from a catalog, read [Contributed and catalog tools](references/contributed-tools.md).

For actions on a query-backed list or its selection, use [the DataPage menu](../cratis-components-display-list/SKILL.md).
