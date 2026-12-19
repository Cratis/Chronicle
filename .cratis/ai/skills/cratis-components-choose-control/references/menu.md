<!-- cratis-ai-managed: skills/cratis-components-choose-control/references/menu.md -->
# Menu

## Contents

- When to use it
- Default path
- Placement
- Closing and focus
- Keyboard
- A small form in the panel
- Opening it from the host
- Pitfalls

## When to use it

`Menu` opens a panel anchored to a trigger you render. Use it for the actions of one row, for an overflow of less common actions, or for a small form that belongs next to the control that opens it.

| Need | Use instead |
|---|---|
| Actions on the row selected in a list | The DataPage action bar (`cratis-components-display-list`) |
| A row of page-level actions | `ActionMenubar` |
| A title, a footer, or blocking the page | `Dialog` (`cratis-components-coordinate-feedback`) |
| Picking a value | `Dropdown` or `ComboBox` |

## Default path

1. Import `Menu` and `MenuItem` from the Menu area. Its styles are part of the aggregate Components stylesheet; with per-area sheets, add the Menu sheet (see `cratis-components-theme-application`).
2. Give the menu a `label`. It is required and names the panel for assistive technology.
3. Render the trigger yourself in `trigger`, and spread the props it receives onto the element that opens the menu, normally a `Button`. They carry the anchor reference, the click handler and the popup, expanded and controls attributes. The second argument tells whether the menu is open.
4. Pass the content as a function. It receives `close`.
5. Render one `MenuItem` per action, with `onSelect` and either `label` or children. `icon` adds a decorative glyph before the label, and `disabled` shows the item but keeps it out of selection and arrow-key movement. Other attributes go to the item's button.
6. Verify with the keyboard: open from the trigger, move with the arrow keys, choose with Enter or Space, and see focus return to the trigger.

The menu holds no value. An item runs your handler; any state it changes is yours. The code is in the composition examples of your language reference.

## Placement

| Option | Values | Effect |
|---|---|---|
| `side` | `below` (default), `right` | The edge of the trigger the panel opens against. |
| `align` | `start` (default), `end` | The edge of the trigger the panel lines up with. |
| `width` | pixels | The panel width, kept between the stylesheet's minimum (`10rem`) and the viewport width less a small margin. Without it the panel fits its content within the same limits. |
| `className` | class name | An extra class on the panel. |

- `align` is physical. Below the trigger, `start` is the left edge and `end` the right edge; beside it, they are the top and bottom edges. It does not flip in a right-to-left layout, so choose the value for the direction you render in.
- For a trigger at the right end of a row, use `end`: the panel's right edge lines up with the trigger's.
- The panel renders outside clipping and scrolling ancestors and stays inside the viewport. A panel below the trigger opens above it when it does not fit below and does fit above.
- Inside a dialog, the panel stacks above that dialog.

## Closing and focus

| What closes it | Where focus goes |
|---|---|
| Escape | Back to the trigger, unless focus has already moved elsewhere |
| `close()` | Back to the trigger, unless focus has already moved elsewhere |
| `close(false)` | Not restored; move focus yourself before or after the call |
| A press outside the panel and the trigger | Not restored; it stays where the press put it |
| Choosing a `MenuItem` | Runs `onSelect`, then closes; back to the trigger, unless focus has already moved elsewhere |

Focus returns to the trigger only when nothing else has taken it, which is the case when it was inside the panel as the panel closed. An item that opens a dialog therefore keeps the dialog's focus; no extra code is needed. `close(false)` only skips the return: focus that was inside the panel is lost with the panel, so use it when your code places focus somewhere else. A press inside content the panel itself opens elsewhere on the page, such as a `Dropdown` list or a nested `Menu`, counts as inside and does not close it.

## Keyboard

With the default `menu` role:

- Focus moves to the first enabled item when the menu opens.
- Up and Down move between enabled items and wrap at the ends. Home and End go to the first and the last.
- Enter or Space chooses the focused item.
- Tab closes the menu.

## A small form in the panel

Set `role` to `dialog` when the panel holds a form or other content instead of a list of actions.

- The trigger then announces a dialog popup, the arrow keys are left to the content, and Tab cycles between the panel's tabbable elements.
- On open, focus moves to the first tabbable element. A panel with none takes focus itself, and Tab is then not held inside it, so give the panel at least one focusable control.
- Use ordinary buttons and inputs, not `MenuItem`: a menu item is only valid inside a menu.
- Close it from your own handler with the `close` argument, for example after the form is submitted. Escape and an outside press still close it.
- The panel has no title, no footer and does not block the page. When any of these is needed, use `Dialog`.

## Opening it from the host

The menu keeps its own open state by default. Pass `open` and `onOpenChange` together when the host must open or close it; `onOpenChange` reports every request to open or close, and the menu shows only what `open` says.

## Pitfalls

- Two different components are named `MenuItem`. The one in the Menu area is an action inside a `Menu`; the one in the DataPage area declares an action-bar entry and renders nothing inside a `Menu`. Import each from the area of its parent.
- The trigger toggles the menu, and the panel anchors to it, only through the props the menu hands over. Spread all of them onto one element. A host that opens the menu through `open` still needs them on an element, because the panel is placed against that element.
- `MenuItem` inside a `dialog`-role panel announces an invalid structure and gets no arrow-key movement.
- Do not build a popover by hand for these cases: positioning, outside-press handling and focus return are already handled.
