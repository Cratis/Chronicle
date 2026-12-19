<!-- cratis-ai-managed: skills/cratis-components-coordinate-feedback/references/dialog-props.md -->
# Dialog props

Every prop of the Components `Dialog` frame, one line each. Behavior on closing, dismissal, busy state and focus is described in the skill's Runtime behavior section.

| Prop | What and when |
| --- | --- |
| `title` | Required heading and accessible name. |
| `subtitle` | A secondary line under the heading. The dialog is described by it. |
| `children` | The dialog body. |
| `buttons` | A `DialogButtons` set, a custom footer node, or `null` for no footer. Defaults to OK/Cancel. |
| `okLabel`, `cancelLabel`, `yesLabel`, `noLabel` | Rename the predefined buttons for this dialog. |
| `isValid` | Set to false to disable the confirm button until the input is complete. |
| `isBusy` | Blocks the footer, the close button, Escape and backdrop dismissal while work is pending, and makes the content inert. Header actions stay active. |
| `onConfirm`, `onCancel` | Dedicated handlers for confirm and for cancel-type actions. Return `true` to close, also after calling `closeDialog` yourself. |
| `onClose` | A combined handler that receives the result, used when no dedicated handler applies. Return `false` to keep the dialog open. |
| `refusalFeedback` | Called when a confirm is refused. Returns a `message`, a `focus` element, or nothing to keep the defaults. |
| `initialFocus` | A `DialogInitialFocus` value: `Confirm`, `Cancel` (falls back to `Content` when no dismissing button exists) or `Content` (the title). |
| `visible` | Controlled open state. Set it only when rendering `Dialog` outside `useDialog`. |
| `dismissable` | Combined default for the X, Escape and backdrop dismissal. |
| `showCloseButton`, `closeOnEscape`, `dismissOnOutsideClick` | Override one dismissal path. |
| `closeAriaLabel`, `closeIcon` | Name and glyph of the header close button. |
| `placement` | `center`, or `start`/`end` for a full-height side sheet on that inline edge, which flips in right-to-left layouts. Its slide-in respects reduced motion. |
| `width`, `style`, `contentStyle`, `className` | Size and styling of the root and content. |
| `pt` | Per-part attributes for `backdrop`, `positioner`, `root`, `header`, `title`, `subtitle`, `headerActions`, `close`, `content`, `footer`, `confirm` and `cancel`. The first three carry `data-placement`. |
| `headerActions` | Actions such as Help, rendered before the close button. Not disabled by `isBusy`; disable them yourself. |
| `hideGlobalHeaderActions` | Leaves the app-wide header actions out of this dialog. |
| `sliceLocation` | The opener's module, feature and slice, passed to the app-wide header actions. |
| `isCommandDialog` | Set by the command dialogs. Do not set it yourself. |
| `resizable`, `ptOptions`, `unstyled` | Deprecated; remove them and style through `pt` and CSS. |
| `DialogPlacement`, `DialogParts`, `ConfirmCallback`, `CancelCallback`, `CloseDialog`, `DialogRefusalFeedback` | Types of these props. This `CloseDialog` is the `onClose` signature, not Arc's `closeDialog`. |
