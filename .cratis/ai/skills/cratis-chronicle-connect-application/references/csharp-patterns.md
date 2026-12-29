<!-- cratis-ai-managed: skills/cratis-chronicle-connect-application/references/csharp-patterns.md -->
# C#: ask what a scope usually does (behavior patterns)

The kernel can mine established behavior from recorded events. `eventStore.Patterns` only queries those answers; nothing is mined in your process. An answer is an inference about the past, **not a prediction or a permission**. An empty answer means nothing is established for that context, not that the action never happens. Names are illustrative.

```csharp
using Cratis.Chronicle.Concepts.Patterns;

var usual = await eventStore.Patterns.GetPatternsAt(userId);
foreach (var pattern in usual)
{
    var action = pattern.Facets.ValueOf(FacetName.CommandType);
    var share = pattern.Confidence.Value;
}
```

The first argument is the scope (a `PatternGroupingKey`, convertible from a string): normally the acting user's identity subject, not an event source ID.

| Call | Answers |
| --- | --- |
| `GetPatternsAt(scope, moment, alsoConstraining)` | What usually happens at this point in the week. `moment` defaults to now at the process's local offset; the day and time bucket are derived from it. `alsoConstraining` adds facets to the question |
| `GetUsualActions(scope, context)` | What usually happens in a context that is not a moment; at most one answer per action |
| `GetPatterns(scope, context)` | Which established patterns cover a known action: put the labeled action, such as `"Command: DispatchParcel"`, in `FacetName.CommandType`. Most specific first, then most confident |
| `GetPatternsForScope(scope)` | Every stored pattern for the scope, including those below the confidence threshold; for browsing |
| `GetScopes()` | Scopes that hold patterns; not an identity directory |

The first three also accept `minimumConfidence: new PatternConfidence(0.8)` (default: the kernel's configured minimum), `maximumResults: 3` (default: ten) and a cancellation token.

- **Context:** `FacetSet.Empty.With(FacetName.AggregateType, "Parcel").With(FacetName.Day, DayOfWeek.Monday.ToString())`. `With` returns a new set and replaces an existing value for the same name. Facet names: `CommandType`, `InitiatorType`, `InitiatorId`, `OnBehalfOf`, `CausedByCommand`, `CorrelationRootId`, `AggregateType`, `Year`, `Month`, `Day`, `TimeBucket`. A facet the kernel is not configured to mine is discarded and does not narrow the answer.
- **Moment:** on a server the default is the server's clock and offset, not the user's; pass a `DateTimeOffset` carrying the user's offset.
- **An added facet is not a filter:** in `GetPatternsAt` and `GetUsualActions` a pattern answers when everything it was established on, apart from its action, appears in the question. A pattern established only on the day and time bucket therefore still answers a question that also names `AggregateType`. Read `Facets` to see what each row was established on, and keep only the actions the application offers in that situation before showing them.
- **Time bucket:** prefer `GetPatternsAt` over computing buckets yourself. When you need one, `moment.ToTimeBucket()` on a `DateTimeOffset` applies the kernel's rule (`EarlyMorning`, `Morning`, `Midday`, `Afternoon`, `Evening`, `Night`).
- **Result:** `BehaviorPattern` has `GroupingKey`, `Facets`, `Confidence` (0 to 1), `Support` (0 to 1), `Occurrences` (a mining count, not an audit total), `Weight` (decays when the behavior goes unseen), `FirstSeen` and `LastSeen`. `pattern.Facets.Constrains(name)` tells whether the pattern fixes that facet.
- **Checking normality:** a result that only fixes the day or time does not establish that the action is normal; require `pattern.Facets.Constrains(FacetName.CommandType)`.
- **Naming the action:** the last causation link other than root or unknown determines the action. The label can be `Command: <name>`, `Reactor: <id>`, `Request: <template>` or the link type; when there is no such link, the event type is the fallback. Arc records the short command name. When appending directly, wrap the work:

```csharp
using (client.CausationManager.BeginScope(
    "Command",
    new Dictionary<string, string> { [WellKnownCausationProperties.CommandType] = "DispatchParcel" }))
{
    await eventStore.EventLog.Append(parcelId, new ParcelDispatched("Dock A"));
}
```

Use a scope, not `CausationManager.Add`, so the command does not appear to cause later unrelated appends.

Pattern mining is switched on and tuned in the kernel configuration. Scope values and actor facets are query input, not credentials, and can be personal data.
