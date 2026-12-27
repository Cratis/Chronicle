<!-- cratis-ai-managed: skills/cratis-chronicle-connect-application/references/typescript-patterns.md -->
# Query behavior patterns from the Node client

`store.patterns` reads behavior the kernel has already mined from recorded events, scoped to the store and namespace of the handle. It never mines on demand. An empty array means nothing clears the thresholds, not a failed request; authorization, validation, server and transport failures reject the promise. Names are illustrative.

```ts
import { FacetName, TimeBucket, DayOfWeek, type FacetSet } from '@cratis/chronicle';

const usualNow = await store.patterns.getPatternsAt(userId);                  // default: what is usual right now
const action = usualNow[0]?.facets[FacetName.CommandType];

const context: FacetSet = { [FacetName.Day]: DayOfWeek.Monday, [FacetName.TimeBucket]: TimeBucket.Morning };
const usual = await store.patterns.getUsualActions(userId, context);
const isNormal = await store.patterns.getPatterns(userId,
    { ...context, [FacetName.CommandType]: 'Command: RegisterInvoice' }, { minimumConfidence: 0.8, maximumResults: 10 });
```

| Method | Answers |
| --- | --- |
| `getPatternsAt(scope, moment?, options?)` | Usual actions at a moment (default now, local system offset); derives `Day` and `TimeBucket` |
| `getUsualActions(scope, context, options?)` | "What is usually done here?" Ranked by confidence, at most one per action |
| `getPatterns(scope, context, options?)` | "Is this known action normal?" Every facet of a match must appear in the context; ranked by specificity, then confidence |
| `getPatternsForScope(scope)` | Every established pattern for the scope, without limits |
| `getScopes()` | Grouping keys that hold established patterns |

- **Scope** is the grouping key, normally a user ID.
- **Options:** `minimumConfidence` (0–1) and `maximumResults`; omitting either selects the server default. `getPatternsAt` also takes `alsoConstraining: FacetSet`; pass `undefined` as the moment to keep "now". The derived `Day` and `TimeBucket` override those keys in `alsoConstraining`.
- **Moment:** on a server the default is the server's clock and offset, not the user's; pass the user's local moment. Shape: `{ instant: Date, offsetMinutes }`, minutes east of UTC, an integer from -840 to 840. Do not add the offset to the `Date` yourself; an invalid date or offset rejects with `RangeError` before any query.
- **An added facet is not a filter:** in `getPatternsAt` and `getUsualActions` a pattern answers when everything it was established on, apart from its action, appears in the question. A pattern established only on the day and time bucket therefore still answers a question that also names `AggregateType`. Read `facets` to see what each row was established on, and keep only the actions the application offers in that situation before showing them.
- **Facets:** `FacetName` has `CommandType`, `InitiatorType`, `InitiatorId`, `OnBehalfOf`, `CausedByCommand`, `CorrelationRootId`, `AggregateType`, `Year`, `Month`, `Day`, `TimeBucket`. The kernel ignores facets it does not mine instead of returning nothing, so an unmined facet silently widens the answer. `{}` constrains nothing; empty values are dropped.
- **Time buckets** (start inclusive, end exclusive, at the moment's offset): `EarlyMorning` 05–08, `Morning` 08–11, `Midday` 11–14, `Afternoon` 14–17, `Evening` 17–22, `Night` 22–05. `toTimeBucket(moment)` and `toDayOfWeek(moment)` apply the same rule; days are the English names `Sunday`–`Saturday`.
- **Result:** each `BehaviorPattern` has `id`, `groupingKey`, `facets`, `confidence`, `support`, `occurrences` (bigint), `weight`, `specificity`, `firstSeen` and `lastSeen` (`Date` or `undefined`).

A pattern is a statistical hint for suggestions or anomaly review. Never use it as authorization or as proof that something happened.
