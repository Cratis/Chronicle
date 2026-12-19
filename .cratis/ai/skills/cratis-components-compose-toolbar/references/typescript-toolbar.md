<!-- cratis-ai-managed: skills/cratis-components-compose-toolbar/references/typescript-toolbar.md -->
# Toolbar props in TypeScript (React)

## Contents

- Conventions
- Toolbar
- ToolbarButton
- ToolbarGroup and ToolbarSeparator
- ToolbarSection and ToolbarContext
- ToolbarFanOutItem
- ToolbarFolder
- Slots and layout
- State attributes

## Conventions

Props are optional unless marked required. `Icon` (from `@cratis/components/Common`) is `string | ReactNode`: a React node, or a complete icon-font class string. A tooltip position is `'top' | 'right' | 'bottom' | 'left'`.

Each `pt` part takes the HTML attributes of its element. They are spread first, so the component's own role, accessible name and handlers win, and a part's `className` is appended. A panel part's `id` becomes the id the trigger's `aria-controls` points to.

## Toolbar

| Prop | Type |
|---|---|
| `children` (required) | `ReactNode` |
| `orientation` | `'vertical' \| 'horizontal'` |
| `focusMode` | `ToolbarFocusMode`: `Arrows`, `SingleTabStop`, `None` |
| `aria-label`, `aria-labelledby` | `string`; `aria-labelledby` wins when both are set |
| `draggable` | `boolean`, the default for child buttons |
| `onItemDragStart` | `(data: unknown, event: React.DragEvent) => void` |
| `className` | `string` |
| `pt` | `ToolbarParts`: `root` (`div`). Its `onKeyDown` runs before toolbar navigation; calling `preventDefault` or `stopPropagation` there cancels the move. |

## ToolbarButton

| Prop | Type |
|---|---|
| `title` (required) | `string`, the accessible name and tooltip |
| `icon` | `Icon` |
| `text` | `string`; when non-empty it renders instead of the icon on a compact button. List rows and drawer tiles ignore it and show the icon with `title`. |
| `active` | `boolean`; any boolean sets `aria-pressed` |
| `onClick` | `() => void` |
| `tooltipPosition` | tooltip position; compact buttons only, since rows and tiles show no floating tooltip |
| `draggable` | `boolean`, overriding the toolbar's |
| `data` | `unknown`, transferred as JSON |
| `onDragStart` | `(data: unknown, event: React.DragEvent<HTMLButtonElement>) => void` |
| `className` | `string` |
| `pt` | `ToolbarButtonParts`: `root` (`button`), `icon` (`span`), `label` (`span`). `root` carries `disabled`, `tabIndex` and an `aria-pressed` override; it cannot replace `aria-label` or `onClick`. |

## ToolbarGroup and ToolbarSeparator

| Prop | Type |
|---|---|
| `ToolbarGroup.children` | `ReactNode` |
| `ToolbarGroup.orientation` | `'vertical' \| 'horizontal'` |
| `ToolbarGroup.slotName` | `string` |
| `ToolbarGroup.pt` | `ToolbarGroupParts`: `root`, `slot`, `incoming`, `outgoing` (all `div`) |
| `ToolbarSeparator.orientation` | `'vertical' \| 'horizontal'`, the palette's direction |
| `ToolbarSeparator.pt` | `ToolbarSeparatorParts`: `root` (`div`) |

## ToolbarSection and ToolbarContext

| Prop | Type |
|---|---|
| `ToolbarSection.children` (required) | `ToolbarContext` elements, as direct children |
| `ToolbarSection.activeContext` | `string` |
| `ToolbarSection.orientation` | `'vertical' \| 'horizontal'` |
| `ToolbarSection.pt` | `ToolbarSectionParts`: `root` (`div`), `context` (`div`, applied to every context) |
| `ToolbarContext.name` (required) | `string`, unique within the section |
| `ToolbarContext.children` (required) | `ReactNode` |
| `ToolbarContext.slotName` | `string` |

## ToolbarFanOutItem

| Prop | Type |
|---|---|
| `icon` (required) | `Icon` |
| `tooltip` (required) | `string`, naming the trigger and the panel |
| `children` (required) | `ReactNode` |
| `fanOutDirection` | `'right' \| 'left' \| 'up' \| 'down'` |
| `tooltipPosition` | tooltip position of the trigger |
| `className` | `string` |
| `pt` | `ToolbarFanOutParts`: `root` (`div`), `trigger` (`button`), `panel` (`div`) |

## ToolbarFolder

| Prop | Type |
|---|---|
| `icon` (required) | `Icon` |
| `title` (required) | `string`, naming the trigger and a compact panel; a drawer panel is named by `heading`, which defaults to `title` |
| `children` | `ReactNode` |
| `mode` | `ToolbarFolderMode`: `'grid' \| 'list'`; compact panels only, a drawer always shows tiles |
| `presentation` | `ToolbarFolderPresentation`: `'compact' \| 'drawer'` |
| `folderDirection` | `'right' \| 'left'`; fixed for a compact panel, the preferred side for a drawer beside a vertical toolbar |
| `maxColumns` | `number`; caps a compact grid and a drawer (in either `mode`); a compact list ignores it |
| `tooltipPosition` | tooltip position of the trigger |
| `heading` | `string`, drawer only |
| `closeLabel` | `string`, drawer only |
| `items` | `ReadonlyArray<ToolbarDrawerItem>`, drawer only |
| `onActivate` | `(item: ToolbarDrawerItem) => void` |
| `onItemDragStart`, `onItemDragEnd` | `(item: ToolbarDrawerItem, event: DragEvent<HTMLButtonElement>) => void` |
| `draggable` | `boolean`, for catalogue tiles |
| `closeOnInsert` | `boolean` |
| `className` | `string` |
| `pt` | `ToolbarFolderParts`: `root` (`div`), `trigger` (`button`), `panel` (`div`), `drawerHeader` (`div`), `drawerTitle` (`span`), `drawerClose` (`button`), `tile` (`button`), `tileIcon` (`span`), `tileLabel` (`span`) |

`ToolbarDrawerItem` is `{ id: string; title: string; icon: Icon; payload: unknown; disabled?: boolean; disabledReason?: string }`.

## Slots and layout

| Prop | Type |
|---|---|
| `ToolbarSlotProvider.children` (required) | `ReactNode` |
| `ToolbarSlot.slotName` (required) | `string` |
| `ToolbarSlot.children` (required) | `ReactNode` |
| `ToolbarSlot.order` | `number` |
| `ToolbarLayout.name` (required) | `string` |
| `ToolbarLayout.children` | `ReactNode`, the fallback |
| `ToolbarLayout.orientation` | `'vertical' \| 'horizontal'` |
| `ToolbarLayout.pt` | `ToolbarLayoutParts`: `root`, `slot`, `incoming`, `outgoing` (all `div`) |
| `useToolbarSlot(slotName: string)` | returns `ReactNode[]` |

## State attributes

Target these in CSS and tests: `data-active` and `data-selected` (selected tool, active context), `data-context-name` (contexts), `data-open` (open folder or fan-out), `data-transitioning` (sections and slot hosts mid-change), `data-expanded` and `data-direction` (panels), `data-settled` (fan-out), `data-mode`, `data-presentation` and `data-side` (folder panel), `data-item-id` and `data-disabled` (tile), `data-dragging` (drawer mid-drag), `data-orientation` (toolbar, group, section, separator, layout), `data-layout-name` (layout).
