<!-- cratis-ai-managed: skills/cratis-screenplay-model-translation/references/boundary-diagnostics.md -->
# Boundary diagnostics

The compiler checks public/private usage across the whole assembled model. The edges it checks are seed appends, command and reaction productions (including refusal branches), capture appends, projection inputs, joins and removals, reducers and constraints. An event-target projection counts its target as an output and its `from` events as inputs; each `from <Event>` under `source events` counts as an input of the capture. Specification fixtures are not checked edges.

| Code | Reported when | Fix |
| --- | --- | --- |
| `PLAY0607` | A command produces a public event. | Produce a private event; publish it from an outbound translation. |
| `PLAY0608` | A local public event is produced outside an explicitly outbound translation. | Move the producer into the outbound slice. |
| `PLAY0609` | An outbound translation produces zero or several distinct local public event types. | One outbound slice per public event; repeated producers of the same type are fine. |
| `PLAY0610` | A foreign event is consumed outside an explicitly inbound translation. | Translate it to a private event in an inbound slice; consume that instead. |
| `PLAY0611` | An outbound translation consumes a public or foreign event. | Consume private local events only. |
| `PLAY0612` | An inbound translation produces a public or foreign event. | Append private local events only. |
| `PLAY0613` | A foreign event is produced locally. | Produce a private event instead. |
| `PLAY0614` | A translation declares or uses public metadata without `direction`. | Add the direction; a repair is offered when exactly one direction fits. |
| `PLAY0615` | An outbound translation contains an external-data capture. | Captures belong in inbound slices. |
| `PLAY0616` | An explicitly inbound translation consumes a private or local event. | Consume foreign events, or move the reaction to an Automation slice. |
| `PLAY0617` | An outbound translation produces a private event. | Produce only the slice's public event. |
| `PLAY0618` | A projection or reducer targets an event outside an explicitly outbound translation. | Move it to the outbound slice, or target a read model. |
| `PLAY0619` | `source events` appears outside an explicitly inbound translation. | Move the capture to an inbound slice. |
| `PLAY0620` | A `source events` block is empty, has a line that is not `from <Event>`, an invalid name or a repeated event. | Fix the block. |
| `PLAY0687` | One `source events` capture reads events from several origins. | Split it into one capture per origin. |
| `PLAY0694` (warning) | An unrouted reaction (no `from`) in a directionless Translate slice has a named trigger, and the trigger and a capture append in that slice resolve to the same event declaration or public import. It can fire even when the model has other errors. | The warning does not by itself fail compilation. With `--warnaserror`, the check fails if `PLAY0694` is in the reported diagnostic set; a `--scope` option or a scope inherited from the validation gate can exclude it. Keep the capture; move the reaction to an Automation slice with its own specifications. There is no automatic split. Adding `direction inbound` alone does not fix a reaction to a captured local fact: explicit inbound rejects that input with `PLAY0616`. |
| `PLAY0700` | A `source events` key is not a required property of every `from` event, or is a `$` context key. | Choose a required key every source event carries. |
| `PLAY0701` | `given capture` or `when capture` names an events capture. | Use `given <Event>` / `when append <Event>`; a repair exists when the capture has one `from` event. |
| `PLAY0809` | `is event source` on a capture that is not `source events`, or on a composite key. | Remove the marker or use a single-property key. |
| `PLAY0268` | A public or foreign import has no executable shape. | Replace the import with `event <Name> from "<origin>"` and declare the typed fields. |
| `PLAY0268` | A capture has no `key`, or a guard expression, tag or mapping is outside the executable set. | Add the key; use the admitted guard grammar, literal tags and mapping sources. |
| `PLAY1148` | A tag assertion is misplaced, has an invalid value or combines `no tags` with another tag assertion. | Under each `then` event, list literal tags in order or use one `no tags`. |
| `PLAY0270` (information) | A capture has a non-event `source`. | None needed: the source is integration metadata, never contacted by specifications. |
| `PLAY0273` | Binding refuses the model, for example a capture outside a `Translate` slice, or a capture that reads or appends an undeclared event or sets a property the event does not declare. | Follow the message. |

Only `PLAY0614` and `PLAY0701` have automatic repairs. The other boundary codes change which events a slice consumes, produces or publishes, so they are contract decisions for the author.
