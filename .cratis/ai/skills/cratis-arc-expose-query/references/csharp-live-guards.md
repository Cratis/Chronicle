<!-- cratis-ai-managed: skills/cratis-arc-expose-query/references/csharp-live-guards.md -->
# Guard and re-evaluate live queries in C#


## Emission guards

The initial authorization filter runs when the subscription opens; do not rely on that verdict alone for long-lived access. `IGuardObservableQueryEmission` runs before every delivery, including snapshots, after interception. Arc discovers it. On the hub (WebSocket and SSE) it runs while the connection's output is held, so a slow guard delays other subscriptions' frames and keep-alive pings on that connection: prefer a fast local cache and pass the guard context's `CancellationToken` to I/O.

```csharp
public class RequireActiveSession(ISessions sessions) : IGuardObservableQueryEmission
{
    public async Task<ObservableQueryEmissionVerdict> Guard(ObservableQueryEmissionContext context)
    {
        var sessionId = context.Principal?.FindFirst("sid")?.Value;
        return sessionId is not null && await sessions.IsActive(sessionId, context.CancellationToken)
            ? ObservableQueryEmissionVerdict.Allow
            : ObservableQueryEmissionVerdict.DenyAndTerminate;
    }
}
```

| Verdict | Effect |
| --- | --- |
| `Allow` | Deliver the result |
| `Suppress` | Withhold this emission; the subscription stays open. A subject snapshot without `waitForFirstResult=true` answers 202; with it the snapshot skips the emission and keeps waiting for an allowed one, a terminal verdict, the timeout, or the source ending first (500). An `IAsyncEnumerable<T>` snapshot leaves the item out and answers 200 with the allowed items |
| `DenyAndTerminate` | Send nothing, report unauthorized, end the subscription. A snapshot answers 403 |
| `Unavailable` | The check could not complete right now. Send nothing and end the operation; only the callers named here see a retryable failure. A snapshot answers 503 with `Retry-After: 1` and a retryable result. On the hub, a connection that opted in gets a terminal `Unavailable` for a subscription that carries a revision, and retries that subscription with backoff. Every other path (hub without opt-in or revision, single-query SSE or WebSocket) reports unauthorized |

Return `DenyAndTerminate` when access is refused. Return `Unavailable` only when the guard's own dependency (a permission or session lookup) is temporarily unreachable and the caller should retry.

Several guards: the most restrictive verdict wins (`DenyAndTerminate`, then `Unavailable`, then `Suppress`, then `Allow`). A denial stops evaluation; `Unavailable` does not, so a later guard's denial still wins. Discovery order is not a contract, so keep guards independent. A non-fatal exception thrown while constructing or running a guard counts as `DenyAndTerminate` and is logged as an error; ordinary teardown of an ended subscription is the exception described next. Every registered guard applies to every guarded delivery of every query and runs in turn until one denies; a cancellation because the subscription ended also yields `DenyAndTerminate` but is not logged. Because guards are not scoped to a query, a guard that cannot be constructed denies every emission that reaches the guards, live or snapshot (a snapshot with no readable value answers 202 without running any guard): check that its constructor dependencies are registered. `Suppress` does not move the delta baseline: the next allowed emission is diffed against the last admitted snapshot, so its change set carries the net difference since then. A withheld change that has since been reverted is not sent. When the next allowed emission states its changes (`ObservedCollection<T>` with `Changes` set), its change set holds only the items it names, so a withheld change to another item can be lost; combine `Suppress` with stated changes only where that loss is acceptable.

When access depends on mutable state, `StateAwareEmissionGuard<TState>` supplies a fail-closed implementation: override `GetKey(context)`, `Read(key, cancellationToken)` and `Decide(principal, state)`. Missing keys, missing state, read failures and rejection terminate delivery; override `OnDenied` for diagnostics. For a decision tied to the opened subscription, a filter can set `QueryContext.SubscriptionScope`; the guard reads a snapshot via `context.SubscriptionScope`.

`ISessions` is the application's own contract. The context carries `QueryName`, `Arguments`, `Principal`, `ServiceProvider`, `IsFirstEmission` and `IsSnapshot`.

## Row narrowing

Row narrowing restricts which rows of a read model a caller can get, inside the provider query, so no query on that model can return a row the caller may not see. Derive from `QueryRowNarrowing<TReadModel, TKey>`:

```csharp
public class PermitsInOwnZones(IZoneAccess access, ICurrentPrincipalAccessor principals) : QueryRowNarrowing<ParkingPermit, ZoneName>
{
    protected override Expression<Func<ParkingPermit, ZoneName>> Key => permit => permit.Zone;

    protected override bool AppliesTo(QueryContext context) =>
        principals.Current?.IsInRole("inspector") != true;

    protected override async ValueTask<IEnumerable<ZoneName>> GetAllowedKeys(QueryContext context) =>
        await access.ZonesFor(principals.Current);
}
```

When a predicate applies, Arc composes it into `IQueryable` before rendering, or filters a materialized object sequence in memory. Other shapes (including subjects) fail closed; scope live data in the producer.

`Key` selects the property to restrict on, `GetAllowedKeys` returns the values the caller may see, and the optional `AppliesTo` exempts callers. Register it with `services.AddSingleton<IQueryRowNarrowing, PermitsInOwnZones>()`. `IZoneAccess` is the application's own contract. Implement `IQueryRowNarrowing` directly only when the restriction is not a key list. `cratis-arc-authorize-request` (where installed) covers the surrounding access rules.

## Date-sensitive live queries

A live list such as "permits expiring today" must change at midnight even when no data changes. Re-evaluate the candidates at clock boundaries:

Inject `IClockBoundaries` (namespace `Cratis.Arc.Calendar`) and create one boundary context for the subscription with `await clockBoundaries.Begin(tenant, operationZone, token)`; pass `null` for the zone to use the tenant's or application's zone. Observe the candidates without a clock-bound predicate, then:

```csharp
return collection.Observe(ignoreQueryContext: true).ReevaluateAtBoundaries(
    context,
    (permits, reading) => new ClockEvaluation<IEnumerable<ParkingPermit>>(
        [.. permits.Where(permit => permit.ValidUntil == reading.Today)],
        LocalDateChanges.NextLocalDateChange(reading.Zone, reading.Instant)));
```

Use a bounded candidate set: the calendar predicate must see all candidates before any paging. The evaluation returns the answer and the next instant at which the clock alone could change it, or `null` when it cannot. That instant must be later than `reading.Instant`; use the zone-aware helper, because adding 24 hours is wrong across daylight-saving changes. The zone is resolved once per subscription. In a spec, advance the registered `FakeTimeProvider` past local midnight and assert a new emission without a database write. Use this only when the result depends on the current local date; otherwise return the provider subject directly.

For a one-off business date in a query or command, inject `IApplicationCalendar` and pass the instant yourself; it never reads a clock:

```csharp
ClockReading reading = await calendar.Read(timeProvider.GetUtcNow(), tenant, null, token);
DateOnly today = reading.Today;
```

`reading.DateOf(instant)` gives the local date of another instant; `Today.AddDays(-1)` steps calendar days. The zone is the operation's own when one is passed, else the tenant's, else `Calendar:TimeZone`. Arc never takes a zone from the request. When tenants have different zones, add a class implementing `ICanProvideTenantCalendar`; it is discovered automatically:

```csharp
public class TenantZones(ITenantSettings settings) : ICanProvideTenantCalendar
{
    public async ValueTask<string?> Provide(TenantId tenant, CancellationToken token) =>
        (await settings.For(tenant, token))?.TimeZone; // an IANA id, or null for the application zone
}
```

`ITenantSettings` stands for the application's own lookup. A zone that is not an IANA id throws `TimeZoneIsNotAnIanaZone`; nothing falls back to UTC. An evaluation whose next boundary is not later than `reading.Instant` ends the live subject with `ClockBoundaryIsNotInTheFuture`. The host needs time-zone data (`tzdata` in a container).
