---
name: cratis-components-diagnose-screen
description: "Use when a screen built with Cratis Components misbehaves and the cause is unknown: renders unstyled, sends no request, Confirm stays disabled or does nothing, a row is missing after a successful command, details show the previous row, the page collapses. Routes the symptom to the first check. Not for a slice whose backend outcome is missing (`cratis-platform-diagnose-slice`) or a stale live query (`cratis-arc-diagnose-live-query`)."
---
<!-- cratis-ai-managed: skills/cratis-components-diagnose-screen/SKILL.md -->

# Diagnose a screen: route the symptom to the first check

## Contents

- Three separate checks
- Default path
- Symptom to first check
- Confirm does nothing
- A successful command does not show in the list
- Avoid
- Related skills

## Three separate checks

A screen works when three independent things work. Decide which one failed before changing anything.

| Check | Proven by | Owned by |
| --- | --- | --- |
| The command succeeded | A request left the browser and its result is successful | The form (`cratis-components-submit-form`), then the backend |
| The query returned the row | A successful, ready query result contains the expected identity | The list (`cratis-components-display-list`), then the read model |
| The screen is styled and laid out | The rendered layout and the computed styles in the browser's inspector are the intended ones | `cratis-components-theme-application` |

- `Arc` (from Arc React) executes commands and runs queries through the generated proxies. `CratisComponentsProvider` supplies UI configuration only; it never replaces `Arc`.
- An empty-state message is not a diagnosis: a failed, unauthorized or pending query can look like "no rows". Read the query status.
- A `CommandDialog` that closes on its normal submit path ran its command successfully; that does not prove the list has the row yet. A plain `Dialog` runs no command of its own, so its closing proves nothing about one. The reverse does not hold either: a successful command can leave `CommandDialog` open, so read the command result, not the dialog.

## Default path

1. **Observe, do not guess.** Open the browser's network panel and console. Note whether the button is disabled, whether a request leaves, and what its result says.
2. **Find the symptom** in the table below and do its first check only.
3. **Follow the hand-off** to the owning skill for the fix. This skill does not repeat their content.
4. **Leave the evidence intact.** Do not resubmit a command that succeeded, and do not remove validation or styles to see whether the symptom goes away.

## Symptom to first check

| Symptom | First check | Then |
| --- | --- | --- |
| A generated command or query import is missing | The backend slice exists, builds, and proxy generation has run. Never hand-write the command or query class. | `cratis-arc-generate-proxies` |
| A component import from the package root does not compile | The package root is setup-only (provider, configuration, messages, icons). Import each component from its own subpath. | `cratis-platform-upgrade-application` (the matching `cratis/migrate/components-<from>-to-<to>` profile) |
| Type check rejects a stylesheet import | The package stylesheets are imported from TypeScript. Import them from one local CSS file instead. | `cratis-components-theme-application` |
| Components render unstyled | One local CSS file imports `@cratis/components/tokens`, then `@cratis/components/styles`, and the application entry imports that file once. | `cratis-components-theme-application` |
| Product CSS loses to Components styles | The product stylesheet loads after the package imports. Unlayered product CSS beats the layered structural rules whatever its specificity; a product with its own cascade layers must declare the layer order. The token and theme defaults are unlayered too, so an override of those wins only on equal or higher selector specificity and later order. Confirm which rule won in the inspector's computed styles. | `cratis-components-theme-application`, Cascade layers |
| No command or query request appears in the network panel | The request was never sent, so look at the client guards. A command that fails client validation or lacks a required property returns a validation result without a request. A query sends nothing while it is disabled or a required argument has no value. Also check that `Arc` wraps the application. | `cratis-components-submit-form`, `cratis-arc-react-bind-slice` |
| A request leaves but goes to the wrong place or is not found | The request URL against the host: `Arc`'s `origin` and `apiBasePath`, and a dev server that forwards both `/api` and `/.cratis` to the backend. The deprecated `basePath` prop affects neither requests nor routing; set the router's own basename for client routes. | `cratis-arc-react-bind-slice` (`references/typescript-host-requests.md`) |
| A request reaches the backend but is rejected or unauthorized | The request's arguments and credentials, and the result it returns; then backend and authentication logs. | `cratis-arc-validate-command`, `cratis-arc-authorize-request` |
| Confirm stays disabled | Client validity. Every required command property must have a value, including ones the person never types: seed them in `initialValues`, or keep custom controls in sync through `currentValues`. A value first created in `onBeforeExecute` arrives too late. Also check that the dialog's own `isValid` is not `false`. With `autoServerValidate` enabled the server's validation result disables Confirm too: read the validation request's response in the network panel. | `cratis-components-submit-form` |
| Confirm is enabled but does nothing | Work through "Confirm does nothing" below, in order. | `cratis-components-submit-form` |
| The command succeeded but the row is absent | Work through "A successful command does not show in the list" below. Do not resubmit. | `cratis-arc-diagnose-live-query`, `cratis-platform-diagnose-slice` |
| Details show the previous row | Compare three values: the selected item's identity, the argument passed to the detail query, and the result that is rendered. They must refer to the same row. Give row-specific children a `key` of the row identity. | `cratis-components-display-list` |
| A row action runs without a row | `disableOnUnselected` only enables or disables the action. Read the row from the selection passed to the item's `command`. | `cratis-components-display-list` |
| `DataPage` collapses or its paginator is off-screen | `DataPage` fills the height it is given. An ancestor needs a definite height: a viewport height, a sized container, or a flex child that receives a definite height from a sized parent, with `min-height: 0` so it can shrink. Without one the page falls back to a small minimum height. | `cratis-components-display-list` |
| An adapter still shows a built-in control | Adapters replace only the slots they declare; every other slot uses the built-in renderer. `rendererFallback='throw'` turns that fallback into an error; it adds no coverage. | `cratis-components-theme-application` (`references/renderer-adapters.md`) |
| Server rendering crashes on a browser global | The stack trace: it names the code that touched the global. When it points at a custom `overlayEnvironment.getContainer`, that setup reads `document` eagerly; resolve it inside the function and return `null` when there is no DOM. Otherwise the trace names another browser-only surface, such as a portal, canvas or worker, which needs its own browser setup. | `cratis-components-theme-application` |
| Strict Yarn PnP cannot resolve `rxjs` from Arc React (edge case) | An outdated Arc React imports `rxjs` without declaring it. Upgrade `@cratis/arc.react`; the current release needs no workaround. | `cratis-platform-upgrade-application` |

Keying a row-specific child remounts it and resets its React state. It does not guarantee a fresh query result, so the detail view must still tell pending, failed and unauthorized apart from an empty result.

## Confirm does nothing

The button is enabled, it is clicked, and the dialog stays open. First read the command result: when a request left and its result is successful, the command ran, and the dialog stayed open because `onConfirm` did not return exactly `true` or `onClose` returned `false`. Fix that callback and do not retry. Otherwise check in this order:

1. **A command is already running.** While a submission is in flight Confirm ignores clicks and shows a spinner. Look for a request that never returns.
2. **`onBeforeExecute` stopped the submission or returned nothing.** It runs first, before any confirmation. A throw or a rejected promise stops the submission before `confirmBeforeExecute` is asked, and so does a change to the command values while it is running. It is a transformer and must return the values to run with. When it returns nothing, a warning is written to the console and the submission continues with the draft it was handed, including any changes it made to that draft in place; a value it built on a new object and did not return is missing.
3. **`confirmBeforeExecute` did not approve.** It runs after the transform. Only a return value of exactly `true` runs the command. Approval is also discarded when the command values change while the confirmation is pending. Log what the callback returns.
4. **A field is invalid.** Submission is refused and the refusal is announced. When there are validation results, the announcement names the problem and focus moves to the first element marked `aria-invalid`, or to the first focusable control inside it. When no element is marked, or the marked one offers nothing focusable, focus returns to Confirm, or to the dialog title when Confirm is disabled. A disabled Confirm does not submit at all: that is the "Confirm stays disabled" row. Field messages appear on blur by default; look at that field or set `validateOn='change'`.
5. **The command failed without field messages.** An exception or an authorization failure leaves the dialog open. Handle `onFailed`, `onException` and `onUnauthorized`, or read the response in the network panel.
6. **No request left at all.** Use the "No command or query request appears in the network panel" row.

## A successful command does not show in the list

1. Confirm the command result is successful. A disabled button or a rejected request is a different row.
2. Check that the list is bound to an observable query, that it is the intended one, and that its arguments match the new data (filter, parent identity, page).
3. Check that the query is connected and its status is successful, not pending, failed or unauthorized.
4. Decide whether the open subscription has delivered the row. If it has and the table does not show it, the cause is on the screen: a column or global filter, the sort, the current page, or the row key. That stays with `cratis-components-display-list`.
5. If it has not, compare with an independent read of the same query: same signed-in caller, same arguments, same sort and same page. It must be a new network read. Mounting the query a second time in the same application proves nothing, because it shares the open subscription and its cached result; reload the screen, or open it in a second window, and watch the new request in the network panel. Only a ready, successful result is evidence; a not-ready, failed or unauthorized result proves nothing.
6. A ready, successful independent read that still lacks the row proves only that this query, with these arguments, for this caller, leaves it out. Before blaming the projection, check that the row is stored in the read model, then the query's filters, its authorization and its paging. Components does not read the event store, and an accepted command is not a promise that a query shows the row.

Hand off by what steps 5 and 6 show. An independent read that contains the row while the open subscription never delivered it does not by itself prove live delivery is broken; it is the case `cratis-arc-diagnose-live-query` examines. A row missing from the query goes to `cratis-platform-diagnose-slice`. What to show the person while the read model catches up is in `cratis-platform-deliver-slice` (`references/eventual-consistency.md`).

## Avoid

- **Resubmitting to force a refresh.** Each submission is a new command; a dialog that creates an identifier per opening creates another record.
- **Removing validation, or loosening a required property,** to enable Confirm. Seed the value instead.
- **Removing Components styles or adding a vendor theme** to fix a styling symptom. Fix the CSS entry or the layer order.
- **Debugging the backend when no request left the browser.** Find the client guard or host setting that held it back first.
- **Hand-writing a command or query class** because a generated import is missing.
- **Patching the list locally** to show the new row. The observable query delivers the row once the read model and the query include it; the edge case that needs instant feedback is in `cratis-arc-react-bind-slice` (`references/typescript-instant-feedback.md`).

## Related skills

- `cratis-components-submit-form`: seeding values, validation timing, confirmation, what closes the dialog.
- `cratis-components-display-list`: `DataPage`, query-bound tables, selection, query status.
- `cratis-components-theme-application`: CSS entry, cascade layers, provider configuration, renderer adapters, overlay container.
- `cratis-arc-react-bind-slice`: the `Arc` host, dev proxy, query and command result state.
- `cratis-arc-generate-proxies`: missing or stale generated files.
- `cratis-arc-diagnose-live-query`: the query returns the row but the open view does not show it.
- `cratis-platform-diagnose-slice`: the command succeeded but the row never reaches the query.
