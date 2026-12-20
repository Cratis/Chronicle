<!-- cratis-ai-managed: skills/cratis-arc-declare-command/references/csharp-chronicle-streams.md -->
# Stream routing and completion in C#


## Stream routing and completion

Source identity, stream selection and concurrency are separate decisions. Add stream metadata only when one source needs separate routes.

| Declaration | Effect |
| --- | --- |
| `[EventSource<TSource>]`, optionally with a stream name (`Cratis.Arc.Chronicle.Commands`) | Routes the command through a registered event source definition; the definition supplies the source type, validates the stream and declares the concurrency dimensions. The default when definitions are used. |
| `[EventStreamId("{A}:{B}")]` | Stream ID from a literal or a template over command properties. The default when the ID combines command properties. |
| `ICanProvideEventStreamId` | Stream ID that needs real code beyond joining properties. Combining it with a valued `[EventStreamId]` throws `AmbiguousEventStreamId`. |
| `[EventStreamType("name")]`, `[EventSourceType("name")]` | String metadata for commands that do not use definitions. Do not combine with a contradicting definition. |

### Move a command from string routing to a definition

1. Declare the `IEventSource` with `[EventSource("Name")]` and one `[EventStream("Stream")]` per stream the command used. Use the stored strings as names so existing events and observers still match.
2. Replace `[EventSourceType]` and `[EventStreamType]` on the command with `[EventSource<TSource>("Stream")]`. Keep `[EventStreamId]` or `ICanProvideEventStreamId`: the definition does not supply the stream ID.
3. Review each `concurrency: true` flag. While any flag remains on the command, the flagged dimensions plus the event source ID replace the definition's declared dimensions for that command. Remove the flags to adopt the definition's policy, or keep them deliberately.
4. A string attribute you keep must equal the definition's value. A different value, or a stream name the definition does not declare, fails with `EventRoutingContradictsEventSource` instead of appending.

Analyzer `ARCCHR0013` (Info) points to commands whose source string, and stream string if present, uniquely match a declared definition. It stays silent while the stream is undeclared, so declare the stream first. Review the concurrency flags yourself whichever way you apply the suggestion.

Template parts format strings unchanged, enums by name, `DateOnly` as `yyyy-MM-dd`, `DateTime`, `DateTimeOffset` and `TimeOnly` in round-trip `O` form, `TimeSpan` as `c`, and other formattable values with the invariant culture; concepts format their inner value. `{{` and `}}` escape braces. Arc refuses unknown properties, null or blank parts, malformed braces and a resolved ID that is empty or `Default`. Templates interpolate only on Arc commands; on a Chronicle reactor the same attribute value is literal.

To compute the same ID outside the pipeline (a read endpoint, a seed, a spec), call `EventStreamIdTemplate.ResolveFor(command)` (`Cratis.Arc.Chronicle.Commands`) instead of repeating the join. It resolves the attribute or the provider interface exactly as the pipeline does and returns null when neither declares an ID; `EventStreamIdTemplate.Resolve(template, command)` resolves a given template.

`concurrency: true` on `[EventSourceType]`, `[EventStreamType]` or `[EventStreamId]` adds that dimension to the concurrency scope Arc declares, always together with the target event source ID. On a command routed with `[EventSource<TSource>]`, any such flag replaces the definition's declared dimensions for that command. Without any flag, the default optimistic check still narrows by the routing metadata, and flagging only some attributes can widen the check compared with that default. Without read protection `On`, Arc captures a flagged scope after `Handle` returns, while it processes the response; the unflagged default is captured at commit for an event written through an event source definition. When a returned event's own routing replaces the command's definition with string routing, Arc captures that event's default scope while it processes the response as well. Under read protection `On`, Arc only stages the declared dimensions with the events, and Chronicle resolves the scope at commit. Neither reflects what the handler read, so neither guards a decision that read state; for that use a stream decision (below) or `cratis-chronicle-protect-decision`.

Per-event routing overrides the command for one event: `new EventForEventSourceId(id, fact) { EventStream = "Archive" }` selects another stream on the command's definition; setting `EventSource = typeof(OtherDefinition)` selects another definition and its own stream. Neither changes the route used to load command dependencies.

With `IEventRoutes` (`Cratis.Arc.Chronicle.Streams`), `routes.For<AccountHistory>("Statement").WithStreamId("2025-03")` derives a route; `route.Route(id, fact)` creates the routed event, and `IStreamReads.Stream(id, route)` or `StreamType(id, route)` guards a decision on that stream or stream type. To decide from the raw events of the stream the command is already routed to, use `IStreamReads.ForCommand()` in `Provide` and take the `StreamDecision` in `Handle`; its `Append` is guarded by the revision used for the check. See [decide from event history](csharp-history.md).

Return `CompleteStream` (for example `route.Complete()`) to stop future writes to a stream; it does not protect a decision from concurrent changes. A default or unset stream ID cannot be completed; the command gets a validation failure. A command with a declared key, a specified ID from `ICanProvideEventSourceId` or an event source ID returned by the handler completes that stream for its source only; a declared event source type narrows it further. Otherwise, including `EventSourceId.Unspecified` and the ID Arc generates for a keyless command, it closes that stream type and ID across every source.

- Arc commits the events first and completes separately, with no expected-tail guard: another writer can append in between.
- If completion fails or the process stops in that window, the events stay committed and the stream stays open. A failed command result is not a rollback: retry completion alone and never append the events again.
- Completing an already completed stream succeeds. Once completed, a later append is refused with a validation failure naming the closed stream.
