<!-- cratis-ai-managed: skills/cratis-arc-declare-command/references/csharp-chronicle-record.md -->
# Transaction, subject and audit record in C#


## Transaction boundary

One top-level command is one transaction: Arc starts it before `Handle` runs, enrolls the returned events, and commits or rolls back on the command's result. This holds for a model-bound command over HTTP, one executed through `ICommandPipeline`, one returned by a reactor and one run in a `CommandScenario`. Keep one transaction within one event store, namespace and event sequence. Return events and let Arc commit; that is the default.

| Situation | What happens |
| --- | --- |
| A command executed from inside another command's `Handle` | It joins the outer transaction, and its returned events commit only when the outer command does. An aggregate the nested command commits explicitly is different: it can commit the shared transaction at once, and a later failure of the outer command cannot then undo it. Do not commit an aggregate inside a nested command. Its successful result means "enrolled", not "committed". Inspect the nested result and propagate a failure, or the outer command commits despite it. Not when either command's `Handle` can return an operation: the nested command is then rejected with `InvalidCommandOperation` before it runs. |
| Several commands returned by one reactor | Separate transactions: earlier ones stay committed when a later one fails. Return one command when the events must commit together. |
| A command executed through `ICommandPipeline` from a controller action | Its own transaction, committed when `Execute` returns. A later failure of the action does not undo it. The action's own transactional appends commit when the action ends. `Execute` reports a refusal or failure in the returned `CommandResult` and the action carries on: an unchecked failed result leaves the action successful and its own appends committed. Check `IsSuccess` after every `Execute`. Returning the failed inner `CommandResult` from the action does not fail the action: Arc wraps it as the response data of a successful outer result, and the action's own staged appends still commit. When they must roll back, throw an application exception, with an `IExceptionResponseMapper` giving it the intended status and error code. When the action staged nothing, returning early is enough. |
| A POST controller action as the command | It has a transaction (not with `[AspNetResult]`), but no read protection and no `[GeneratedValue]` parameters. |
| Chronicle's request-level unit-of-work middleware | A different boundary. A command starts its own transaction and never joins it. |

Appending by hand inside `Handle`, when returning the event is not possible:

- `eventLog.Transactional.Append(...)` stages the event in the command's transaction. Awaiting it reports no append outcome, and it throws when no transaction is active.
- A plain `eventLog.Append(...)` persists at once and is never rolled back; a failed one also fails the command when the append went to the command's own event log and belongs to that command. A failed append to another event store, namespace or event sequence is not observed, so check its result yourself. Under read protection `On` it is refused with `ImmediateAppendWhileReadsAreProtected`.
- A read of the event log inside `Handle` sees persisted events only, never the ones still staged.

Anti-pattern: starting work in `Handle` that outlives the command (fire-and-forget, an unawaited continuation). Events it stages after the command completed can be discarded. Await the work, or move it to a reactor.

## Subject and tags

Use `ICanProvideSubject.GetSubject()` on the command for a compliance identity known before handling, or return `(fact, new Subject(customerId.ToString()))` when the decision supplies it. The subject need not own the event source.

- A command property typed `Subject`, or one marked `[Subject]` (`Cratis.Chronicle`, converted with `ToString()`), also declares the subject without code. A typed and a marked property have equal priority, so declare exactly one; `ICanProvideSubject` wins over both.
- A returned `Subject` overrides the command's subject for the returned events only. It arrives after validators, `Provide` and the `Handle` dependencies were resolved, so set the subject on the command when they need it.
- Aggregate `Apply` does not forward the command's subject, declared or returned. Events applied by an aggregate take their subject from the event's own subject metadata, falling back to the event source ID.

- `[EventTag("account", nameof(AccountId))]` tags from an input; `[EventTag("origin", Value = "import")]` adds a constant. Give each attribute a property name or `Value`, never both and never neither (`AmbiguousEventTagValue`). A property that does not exist or is not public and readable fails with `UnknownEventTagProperty`, a null value with `EventTagValueMissing`; an empty string is a valid tag value. A concept contributes the value it wraps.
- For computed tags implement `ICanProvideEventTags.GetEventTags()` on the command, e.g. `=> [new NamedTag("channel", Channel)]`. For a convention shared across commands implement `ICanProvideCommandEventTags.GetEventTags(object command)` on a discovered service; return an empty sequence when not applicable. `[EventTag]`, `ICanProvideEventTags`, `ICanProvideCommandEventTags` and `EventTags` live in `Cratis.Arc.Chronicle.Commands`; `NamedTag` lives in `Cratis.Chronicle`.
- Arc discovers command tag providers by convention and resolves them from the command's service scope, so they may inject scoped tenant or user services. Keep them transient or scoped; a singleton must not capture request values. They run once per command at the first returned-event append, after authorization and validation, and never for validation-only calls or commands that return no events.
- Every command tag source (attributes, `ICanProvideEventTags`, providers, returned `EventTags`) applies only to events the handler returns. Aggregate-root commits and events appended directly to an event log or sequence get none of them; a direct append must pass its own named tags.
- Return `(fact, new EventTags(new NamedTag("batch", batchId)))` to tag all returned events after handling. Set `NamedTags = [new NamedTag("leg", "credit")]` on an `EventForEventSourceId` to tag only that event. Arc merges by name/value pair at append, not during preflight.
- In pipeline extension code, `commandContext.GetEventTags()` reads only the tags the handler returned; `commandContext.ResolveEventTags()` resolves the combined set. A replacement event sequence or unit of work has to support named tags: one that does not fails the tagged append instead of dropping the tags.
- For explicit guards, return `new EventsWithConcurrencyScopes(events, [new(label, new ConcurrencyScope(expected, EventSourceId: accountId))])`: use the expected revision for the exact history read, and a meaningful nonempty scope label. A label identifies a guard; it does not select the history.

## What the audit record keeps

Arc copies public command values into causation, separately from the event itself: `commandType`, `commandTypeFullName`, then every readable public command property under its camel-cased name. This applies to an event the command returns, which also gets `eventSequenceId`, and to any other event appended while the command runs, which does not. An indexer is skipped, and so is a property whose name collides with one of those reserved names. A concept records the value it wraps, numbers and dates are written culture-invariantly, a nested object or collection becomes compact JSON, a null is omitted, and a long value keeps its first 1024 characters followed by `…`.

`[NotAudited]` (`Cratis.Arc.Chronicle.Commands`) and Chronicle's `[PII]` keep a value out. Either may sit on the property, on the positional parameter, on the property's type (a shared concept is then excluded from every command that uses it) or on the command. `[NotAudited]` on the command excludes all of its values; `[PII]` on the command covers only the properties that command type declares, so a property inherited from a base type is still recorded unless it, its type or its declaring type is marked. Exclusion is not recursive: a marking on a member of a nested object does not remove it from that JSON, so mark the containing property, its type, or the whole command with `[NotAudited]`, when nested data is sensitive. Encrypting the event property does not remove the command value from causation. Never store a password or token as a reversible event value.
