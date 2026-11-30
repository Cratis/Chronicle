<!-- cratis-ai-managed: skills/cratis-components-compose-toolbar/references/contributed-tools.md -->
# Contributed and catalog tools

Choose contribution when a feature outside the toolbar subtree owns the tool. Put contributor and consumer under the same `ToolbarSlotProvider` and publish a named `ToolbarSlot` using `slotName`. Consume it through `ToolbarContext.slotName`, `ToolbarLayout name={slotName}` (contributions replace fallback children), or `useToolbarSlot(slotName)`. Set `order` only when ordering matters. Mount and unmount the contributor and verify that the tool appears and disappears.

Choose `ToolbarFolder` with `presentation="drawer"` and `items` for an insertable catalog. `onActivate(item)` tells the host which item to insert; it does not insert the item itself. Set `closeOnInsert` only when activating a tile or completing a drop should dismiss the drawer; it does not wait for the host to persist the insert. Canceled drags should neither insert nor close it. Give a `ToolbarFolder` a `title` and a `ToolbarFanOutItem` a `tooltip`.
