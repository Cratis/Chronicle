<!-- cratis-ai-managed: skills/cratis-screenplay-model-interaction/references/typescript.md -->
# Screenplay UI from a TypeScript project

## Contents

- Setup
- Compile and export the UI
- Read the UI contract
- Look up one result from a web form
- Check a blueprint template reference
- Not supported in this SDK

The examples use a small work-order model. All names in them are illustrative.

## Setup

- The model is `.play` text. Nothing in the Node server compiles it, and no npm package builds or reads Screenplay models. Install the CLI, a .NET global tool that needs the .NET SDK: `dotnet tool install -g Cratis.Screenplay.Tool`. It compiles and exports models (`screenplay`, `screenplay export`) and serves the MCP tools (`screenplay mcp <root>`).
- If the browser renders screens with Scene, add `@cratis/scene.components`. It is the `Cratis.Components` package and brings `@cratis/scene.engine`, `@cratis/scene.model` and `@cratis/scene.react`. It expects `@cratis/arc`, `@cratis/arc.react`, `@cratis/components` and `@cratis/fundamentals` as peers. Use the versions your Arc runtime already uses.

## Compile and export the UI

```bash
screenplay Model --warnaserror                                    # exit 0 clean, 1 defects, 2 could not run
screenplay export Model --format ui --output screens.json         # the UI contract for every screen
screenplay export Model --format ui --scope Facilities.WorkOrders --output screens.json
screenplay export Model --screens --output model.esm.json
```

Run the compile from the project's scripts so CI checks the model on every change. Scope either export with `Module[.Feature…][.Slice]`, including nested features. `--screens` is for ESM only. Over MCP, pass `screens: true` to `read-workspace` with `view: "executable-model"` to admit screens.

## Read the UI contract

The UI contract is plain JSON, so read it with your own types. The members below appear in the export:

```typescript
import { readFile } from 'node:fs/promises';

interface ScreenData { query: string; readModel: string; many: boolean; by?: string; fields: { property: string; label?: string }[]; queryId?: string; route?: string; live?: boolean }
interface ScreenAction { command: string; label: string; subject: 'item' | 'screen'; inputs: { name: string; type: string; from?: string }[]; then?: string; commandId?: string; route?: string }
interface Screen { name: string; slice?: string; title?: string; data: ScreenData[]; actions: ScreenAction[] }
interface UiContract { contract: string; modelRevision?: string; screens: Screen[] }

const ui = JSON.parse(await readFile('screens.json', 'utf8')) as UiContract;
if (ui.contract !== 'screenplay-ui/1') throw new Error(`Unsupported UI contract '${ui.contract}'`);
const reads = ui.screens.flatMap(screen => screen.data.map(data => ({ screen: screen.name, query: data.query, route: data.route })));
```

- `route`, `queryId`, `commandId` and `modelRevision` appear only when the model also has an executable model. Without one the CLI says so on standard error.
- An empty `fields` list means the screen shows every field. In an action input, `from` names the screen value that fills it.
- A screen also has `navigation` (`screen`, `trigger`, `by`, `opens`) and `layout` (`fits`, `regions`). Optional `scene` carries authored presentation, not a resolved template chain. A renderer that does not use Scene can ignore `scene`. UI JSON does not carry availability gates or full behavior wiring; do not infer backend access from it.
- The same model always exports the same bytes. Reject any other `contract` value; do not guess at its shape.

## Look up one result from a web form

Use `Cratis.Components.queryInputForm` when the user types identifiers, submits a single-result query and reads one field of the answer. For example, find a work order's location by its id. Do not load a list and filter it in the browser.

1. Model the query to return a single result, with each argument a `String` or `Uuid` concept. For example, `query WorkOrderById => WorkOrder optional`, then `by id WorkOrderId`.
2. Place the form on a screen. `query` must be a string literal with the exact registered name. The form does not read a `from query` binding:

   ```screenplay
   screen FindWorkOrder
     title "Find a work order"
     component Cratis.Components.queryInputForm lookup
       property query = "WorkOrderById"
       property inputs
         item
           parameter = "id"
           type      = "string"
           label     = "Work order id"
           pattern   = "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}"
       property resultField = "location"
       property submitLabel = "Find"
   ```

3. Register the generated Arc query proxy in the frontend, once per source. A Stage-rendered frontend already emits this for every model query:

   ```typescript
   import { registerQueryIdentity } from '@cratis/scene.components';
   import { WorkOrderById } from './Features/WorkOrders/WorkOrderById.proxy';

   registerQueryIdentity('WorkOrderById', 'Facilities.WorkOrders.WorkOrderById', WorkOrderById);
   ```

   The second argument is a stable identity that is unique to that proxy source. Never use a value the user enters. Stage uses the query's `queryId` from the UI contract. Registering the same name and identity again replaces the entry, which is how hot reload works.
4. Render the Scene inside Arc React's `<Arc>` provider. The form takes the microservice, API base path, origin and HTTP headers from it.

| Property | Meaning |
| --- | --- |
| `query` | Required. The exact, case-sensitive registered name. |
| `inputs` | Required non-empty list. Each entry has `parameter` (the exact proxy argument name), `type` (only `"string"`), `label`, `required` (default true; a blank or whitespace-only value fails) and `pattern` (a whole-value JavaScript regular expression without delimiters, matched in Unicode mode). A duplicate or malformed entry rejects the whole form. |
| `resultField` | Required. One top-level field of the result that holds a string, number or boolean. A property path is not allowed. |
| `label` | The form's accessible name. Default `Query input`. |
| `submitLabel` | The submit button text. Default `Search`. |

How the form behaves at runtime:

- Typing changes drafts only. Submitting with the button or Enter validates every input. It then commits the exact strings, with no trimming or conversion, and runs the proxy's own `perform`. Submitting the same values again retries the query.
- The form shows the field as text, `Not found` when the query returns nothing, or `Unable to load result`. That message covers an unauthorized, invalid or failed query, a list query and a non-scalar field. Server error details are never shown.
- Editing any draft hides the shown result and cancels a pending request. A late reply never shows. Changing the Arc context runs the committed arguments again.
- Each input must match exactly one proxy parameter of type `String` or `Guid`. A number, boolean, list or unknown parameter fails before any request is made. Strings are never converted to `Guid`. Without a `pattern`, or server-side validation, a malformed id reaches the server.
- Configuration errors show where the form would be. A missing registration shows the missing-binding placeholder. Two registrations under one name show `Ambiguous query binding`. Bad `inputs` or a missing `resultField` show `Invalid query input form configuration`.

Gotchas and related registry calls:

- Stage registers every query twice: under its name and under `<Name>:<route without the leading slash>`. If two slices declare a query with the same name, the bare name is ambiguous. Use the qualified form, for example `"WorkOrderById:api/facilities/work-orders/open-work-orders/work-order-by-id"`. The route is in the UI contract.
- Do not also register that name with `registerQuery` or `registerQueries`. To this form, a by-name registration plus an identity registration is ambiguous. Tables and `singleResult` still prefer the by-name registration.
- Call `unregisterQueryIdentity(name, identity)` when a source is deleted or renamed. Call `clearBindings()` when you switch applications; it clears both query and command registrations.
- `resolveExactQuery(name)` returns the constructor, `'ambiguous'` or `undefined`. `registeredQueryNames()` lists every registered name. `subscribeQueryBindings(listener)` returns an unsubscribe function.
- Use `Cratis.Components.singleResult` instead when the host supplies the arguments and the user does not. Its properties are `query`, `queryArguments` (an object), `resultField` and `enabled`. Until `enabled` is `true`, it stays idle and sends nothing.

## Check a blueprint template reference

The source UI contract exposes authored references in `scene.templates` (`name`, `blueprint`, `blueprintVersion`, `slots`), not resolved templates. Check each `template blueprint … version "…"` reference against the host's installed catalogue with `resolveTemplateReference(reference, library)` from `@cratis/scene.engine`:

- `reference` is `{ source, id, blueprint?, version? }`, where `source` is `TemplateReferenceSource.Blueprint` or `TemplateReferenceSource.Own` from `@cratis/scene.model`.
- `library` is `{ own?, blueprints }`. Each source is `{ manifest, layouts?, screenTemplates?, dialogTemplates? }`.
- The result is `{ status, package?, packageVersion?, kind?, message? }`. `status` is `Resolved`, `Malformed`, `UnknownBlueprint`, `VersionNotSatisfied` (the installed blueprint is outside the `version` range) or `UnknownTemplate`.

## Not supported in this SDK

- **Building the UI contract, admitting screens into the executable model, resolving action subjects, resolving a profile's design theme and binding profile shells in code.** There is no published TypeScript API. Use `screenplay export --format ui` or `screenplay export --screens` instead and read the JSON. Over MCP, use `read-workspace` with the `ui-contract` or `executable-model` view as above, and the `ui-profiles` tool.
- **Parsing or writing strings files with an API.** Edit the `<base>.<locale>.strings` files as `key = "value"` text, using the format in the skill's localized-strings reference.
- **A query performer body in `typescript`.** Stage realizes only `csharp` bodies and refuses any other language with `STAGE-IMPL-LANGUAGE`. It emits no fallback or stub. Model the read declaratively (read model, projection and query) or write the performer body in `csharp`.
