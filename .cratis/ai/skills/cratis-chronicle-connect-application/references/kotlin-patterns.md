<!-- cratis-ai-managed: skills/cratis-chronicle-connect-application/references/kotlin-patterns.md -->
# Kotlin: ask what a scope usually does (behavior patterns)

The kernel can mine established behavior from recorded events. `store.patterns` only queries those answers for the store's namespace; it starts no mining in your process. An answer is an inference about the past, **not a prediction or a permission**. An empty answer means nothing is established yet. Names below are illustrative.

Default: ask what a scope usually does at a moment.

```kotlin
import io.cratis.chronicle.patterns
import io.cratis.chronicle.patterns.FacetName
import io.cratis.chronicle.patterns.FacetSet
import io.cratis.chronicle.patterns.PatternGroupingKey

val usual = store.patterns.getPatternsAt(
    PatternGroupingKey("dispatcher-17"),
    alsoConstraining = FacetSet.empty.with(FacetName.AggregateType, "Parcel"),
)
usual.forEach { println("${it.action} ${it.confidence} ${it.occurrences}") }
```

`patterns` is an extension property, so it needs its own import. `PatternGroupingKey` is a string scope, usually a user identity, not an event source ID.

| Call | Answers |
| --- | --- |
| `getPatternsAt(key, moment, alsoConstraining, minimumConfidence, maximumResults)` | What the scope usually does at this moment; `moment` is an `OffsetDateTime` (omitted means now at the JVM's default offset) and sets the `Day` and `TimeBucket` facets, replacing any in `alsoConstraining` |
| `getUsualActions(key, context, minimumConfidence, maximumResults)` | The actions usually taken in this facet context |
| `getPatterns(key, context, minimumConfidence, maximumResults)` | The established patterns that hold in this facet context |
| `getPatternsForScope(key)` | Every pattern for the scope, unfiltered |
| `getScopes()` | Every scope with established patterns in this namespace |

- **Moment:** the time bucket comes from the moment's own offset, not UTC; pass a moment carrying the offset of the person asked about. On a server an omitted moment is the server's clock and zone, not the user's, so always pass the user's local moment there. To build a bucket yourself use `toTimeBucket()` on an `OffsetDateTime` or `ZonedDateTime` (`EarlyMorning` 05–08, `Morning` 08–11, `Midday` 11–14, `Afternoon` 14–17, `Evening` 17–22, `Night` 22–05). A bucket derived any other way asks about a different slot: usually an empty answer that looks like "no established behavior", sometimes another slot's routine.
- **An added facet is not a filter:** in `getPatternsAt` and `getUsualActions` a pattern answers when everything it was established on, apart from its action, appears in the question. A pattern established only on the day and time bucket therefore still answers a question that also names `AggregateType`. Read `facets` to see what each row was established on, and keep only the actions the application offers in that situation before showing them.
- **Facets:** `FacetName.CommandType` (the action), `InitiatorType`, `InitiatorId`, `OnBehalfOf`, `CausedByCommand`, `CorrelationRootId`, `AggregateType`, `Year`, `Month`, `Day` (such as `Monday`), `TimeBucket`. `set.with(name, value)` returns a new set and replaces an existing value; `FacetSet.empty` constrains nothing.
- **Options:** omit `minimumConfidence` (a `PatternConfidence` from 0.0 to 1.0) or set it to zero to use the server's configured threshold. Omit `maximumResults` or set it to zero to use the default limit of 10.
- **Rows:** `BehaviorPattern` has `groupingKey`, `facets`, `occurrences`, `confidence`, `support`, `weight`, `specificity`, `firstSeen`, `lastSeen` (nullable); `action` is its `CommandType` facet, unspecified (`isSpecified` false) for a context-only pattern.
- **Errors:** `PatternsNotSupported` when the event store implementation has no pattern support; an unauthorized, failed or invalid query throws `ChronicleCommandRejected`. No error is turned into an empty answer.
- Scope IDs and actor facets are query input, not credentials, and can be personal data.
