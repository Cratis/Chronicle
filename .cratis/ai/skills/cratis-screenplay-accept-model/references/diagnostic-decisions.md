<!-- cratis-ai-managed: skills/cratis-screenplay-accept-model/references/diagnostic-decisions.md -->
# Repair the decision, not the severity

Save the code, location, selected root and failing gate. Fix the earliest defect that explains the others, then repeat the same gate. When an edit changes what a caller can do or what history means, get the new behavior reviewed rather than calling it a mechanical repair.

Identify a diagnostic's subject from its code and `arguments`, never from the message; messages are for people and may be reworded. The Screenplay CLI's JSON output and the MCP diagnostic views (`diagnostics`, and the `diagnostics` and `executable-diagnostics` views of `read-workspace` and `read-proposal`) carry `arguments` keyed by name. Each argument has a `kind` and a `value`: `text` is verbatim authored text, `keyword` a stable language spelling, `index` a zero-based number, and `declaration` holds the declaration `kind` and its `path` (module, features outermost first, slice, then the declaration name). A diagnostic with no subjects has `{}`; optional arguments are omitted when unknown. Tolerate unknown argument names and keyword values. For example, `PLAY0524` names the `specification`, `step`, `stepIndex`, missing `property` and `type`, plus `example`, `case` or `parameter` when known; `PLAY0268` names the refused construct's enclosing `subject` and any tracking `issue`.

| Observed code | What to inspect and change |
| --- | --- |
| `PLAY0029` | The parser skipped an unknown construct in a slice. Look at its indentation and spelling; confirm the expected declaration is in the resulting model. |
| `PLAY0533` | On by default: a StateChange command nothing issues (no screen action, hook, attached `execute` or reaction). It fails a warnings-as-errors gate. Ask how the caller issues the command and model that issuer; a form alone is not one. Automation and Translate commands are exempt. |
| `PLAY0524` | `screenplay specs` reports `unbound`: a specification step lacks a required property after expansion, usually because a command or event gained a required property. Supply it in the example or step, then confirm the owner accepted the new property. |
| `PLAY1220` | Warning for now, an error in a later language version: a mapping source, non-strict condition or capture `when` clause holds `&&`, `\|\|` or a call such as `Math.max(a, b)`. Rewrite it as a Screenplay condition, or move the logic into a `rule` or inline code block. Do not accept it as final. |
| `PLAY1209` | A query `calendar` is malformed, repeated or has a block beneath it (error), or no tone or fixed filter reads it (warning). Remove the unused calendar or add the clock rule it serves. |
| `PLAY1210`, `PLAY1211`, `PLAY1212` | `no overlap` is malformed, binds incompatible property types, or (warning) routes events to the resource so bookings replace each other. Make each booking its own event source and scope with `per resourceId`. |
| `PLAY0268` | The model is valid but not executable: a construct the executable model cannot represent yet. Accept at source level only and record the target gap; do not delete the construct to make binding pass. |
| `PLAY0980` | An exposed agent operation has no effective `authorize` gate, so any token holder with the scope can call it. Add the gate; the allowlist entry is not a substitute. The editor's suggested `agents` block can also contain such queries. |
| `PLAY1242`, `PLAY1243`, `PLAY1244`, `PLAY1245` | A screen-dialog opener (`open dialog screen`, ESM v84) or toolbar `item … dialog screen`: the target is unknown or ambiguous (warning; qualify it), its `fits` list lacks `dialog`, a key is unknown, repeated or shared by different target queries, or a required key is unbound. Fix the target or its bindings; do not widen `fits` to silence it without the owner. A composite query key the target adopts is `PLAY0661`. |
| `PLAY1246` | `on result` under a screen-dialog opener: it returns nothing. Remove it; a result payload needs its own contract. |
| `PLAY1258` | Error: a role that is not `operator only` carries an `operator only` role, directly or indirectly. Remove the carry, or mark the carrying role `operator only` if only the operator should assign it. |
| `PLAY1259` | Error: a rehearsal or override `authorize` policy needs a subject, command or query data, or recorded state. Name a caller-only policy. |
| `PLAY1260`, `PLAY1261`, `PLAY1262` | Error: `platform` is malformed, indented or repeated; `platform standard` lacks an explicitly authored `agents` block with `tokens personal`; or `platform standard-oauth` is used before OAuth agent tokens exist. Write `platform standard` once, with no body, add the `agents` block deliberately and list only the operations the owner approves. Do not author the block merely to silence the error. |
| `PLAY1265` | Warning: navigation passes parameters, but none is named after the destination screen's key. Rename the parameter to the key the destination reads its data by; the row's field may keep its own name. |
| `PLAY1266` | Warning: the selected table row has no field with the name that keys the shown screen. Add the field to the row type, or key the shown screen by a field the row has. |
| `PLAY1267` | Warning: a `data` or `populate` lookup names neither a `by` or `filter` parameter of the query nor the read model's `key` property. Correct the name; do not add a query parameter merely to silence it. |
| `PLAY1232` | A graph query has the same name as an ordinary query in its slice. Both are agent operations in one name space; rename one. |
| `PLAY0982` | Retired; never reported. From ESM v79 performed and graph queries have operation identities and may be in the `agents` block. Do not remove them from an allowlist on its account. |
| `PLAY1167` | More than 20 operations are exposed to agents. Ask the owner which focused set agents need. |
| `PLAY0479` | Use postfix `optional` on the intended type. This information diagnostic is not a warnings-as-errors tripwire. |
| `PLAY0817` | Put one subject (`for item` or `for screen`) on the action, before its inline label. A toolbar heading is not an action. |
| `PLAY0819`, `PLAY0820` | Name the binding explicitly when case or multiple compatible nominal keys could change the submitted value. Recheck with two distinct IDs. |
| `PLAY0821` | A screen-wide action cannot choose a row to satisfy its guard. Use an item action for row work; don't select an arbitrary row. |
| `PLAY0822`, `PLAY0823` | Decide whether the body chooses events or just their payloads. For possible events, supply the body and its nonempty allowed set, with each distinct event routed correctly. Don't also declare a fixed production list. |
| `PLAY0828`, `PLAY0831` | An onboarding draft may be incomplete. Resolve the application authentication block and the named invitation personas before handoff. A draft warning does not permit signup. |
| `PLAY0833` | Replace inline JSON with the DSL's indented member assignments or list items. Check the model value, not just that the file parses. |
| `PLAY0835`, `PLAY0836`, `PLAY0837` | Give the machine exactly one initial state. Trace reachability and missing outgoing transitions; label a state final only if that is the owner's intended end. |
| `PLAY0838`, `PLAY0842` | A final state cannot transition again. Two unguarded transitions on the same event compete; clarify the choice rather than swapping their order. |
| `PLAY0844`, `PLAY0845` | A workflow needs a trigger and a path from a trigger to each intended node. A node's name alone does not start it. |
| `PLAY1275` | A state starts a workflow that has no trigger for that start. Add `trigger when <StateMachine> enters <State>` for the same machine and state, or a `manual` trigger. If neither fits the owner's intent, remove the `start`. |
| `PLAY0848`, `PLAY0849` | Connect both decision outcomes. A wait without expiry can last forever; model that intentionally or agree a deadline and its consequence. |
| `PLAY0852` | Correct the IANA zone on the app, command or fixture. Do not replace an invalid business zone with UTC just to pass the test. |
| `PLAY0859`, `PLAY0860` | A passive model is for command reads, not query or screen consumers. Find the decision that needs it, or use an active read model for a real read surface. |
| `PLAY0864`, `PLAY0870` | Give each graph node precisely one key. On removal, decide whether incident edges disappear too; declare `detach` or remove edges explicitly if needed. |
| `PLAY0872`, `PLAY0880` | Use node and edge handlers, not a document join, for graph projection. Follow the declared edge direction in the query. |
| `PLAY0881`, `PLAY0883` | The graph query's `return` must populate the result shape with compatible types. A property reached only through an optional path cannot promise a required value. |

On a missing result without diagnostics, check file reachability, whether the query is looking up the full identity, and whether the target actually supports the bound feature. Preserve comments the model owner relies on before applying an edit that canonically prints the file. Use a model note rather than a comment for a question the acceptance gate must detect.

Existing `cratis screenplay validate` scripts may spell `--warnings-as-errors` as `--warnaserror`; neither flag is implied.

## Read the message guidance first

Several frequent diagnostics (for example `PLAY0141`, `PLAY0158`, `PLAY0268`, `PLAY0273`) carry did-you-mean guidance: a valid form, a suggestion or a documented alternative next to the failure. Where the tool prints it, read it and apply the valid form it names before retrying; do not retry blindly. Still identify the subject from the code and `arguments`, never from the message text. `cratis screenplay validate` prints it beneath each diagnostic as `hint:` and `example:` lines, and as `guidance` in JSON output.
