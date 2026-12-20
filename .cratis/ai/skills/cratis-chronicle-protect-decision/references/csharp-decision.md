<!-- cratis-ai-managed: skills/cratis-chronicle-protect-decision/references/csharp-decision.md -->
# Guard an append with a decision in C#



Names are illustrative. **Default: inject the decision read model** into `Handle` (or `Provide`) to refuse and to build the event; it is enrolled in the unit of work under `On`, so a competing append refuses the command. A validator constructor can take it too, but only as an opt-in early-feedback hint: on each validate-only request it is a detached, unguarded, full up-to-date read that protects nothing.

1. The ASP.NET Core host references the `Cratis` package, which brings Arc with its Chronicle integration (`Cratis.Arc.Chronicle`) and that package's build props; host setup is in `cratis-arc-host-application` (where installed). Put the command and validator together in `Features/Trips/Reservations/`. Use `TripId` as the command's only event-source-ID property: it selects both the trip to read and the trip to append to.
2. Share the source ID and event declarations across commands for the same trip. Request `TripCapacity?` in `Handle`. For a trip with no events `Handle` receives `null` or an instance with `Available` 0; the rule refuses both.
3. Leave `CratisReadProtection` unset: the `Cratis.Arc.Chronicle` build props default it to `On`. Without those props do not assume the default. Check with `dotnet msbuild -getProperty:CratisReadProtection`. In deployment, leave `Cratis__Arc__ReadProtection__MaximumMode` unset or set it to `On`; don't lower the maximum when competing writes must be refused.

```csharp
// Features/Trips/Reservations/ReserveSeat.cs
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.Queries.ModelBound;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.ReadModels;
using Cratis.Arc.Validation;
using Cratis.Monads;

namespace Dispatch.Features.Trips.Reservations;

public record TripId(string Value) : EventSourceId<string>(Value);
[EventType] public record SeatOffered;

// SeatReserved.cs
[EventType] public record SeatReserved;

// TripCapacity.cs
[Passive, ReadModel]
public record TripCapacity(TripId Id, [Increment<SeatOffered>, Decrement<SeatReserved>] int Available);

[Command]
public record ReserveSeat(TripId TripId)
{
    public Result<SeatReserved, ValidationResult> Handle(TripCapacity? stock) =>
        stock is { Available: > 0 }
            ? new SeatReserved()
            : ValidationResult.Error("The trip has no seats left.", [nameof(TripId)]);
}
```

## Common mistakes

- Inject the decision model into the command path; an earlier display read does not guard a later append.
- Treat a concurrency refusal as a stale decision; read and decide again rather than resending the event.
- Treat a passing validate-only call (`{url}/validate`) as form feedback. Under `On` it runs the validators against fresh reads, except for advisory ones; under `Off` or `Measure`, and for advisory reads, a validator can see stored state that lags. Either way nothing is guarded or written, so it does not promise that executing the command commits.

## Check the capacity rule

In the `Handle` spec, decide a `ReserveSeat` against `null`, `new TripCapacity(tripId, 0)` and `new TripCapacity(tripId, 1)`; only the last should return the event. This checks the rule, not the guard.

Optional manual check: in a disposable host with one seat left, pause in `Handle()` after the read. Append `SeatReserved` from another process to the same trip and namespace. Confirm that append, then resume. Expect a concurrency refusal and no second reservation.

## Check which read actually guards the append

For a three-reservation limit, give `ReserveSeat` a `RiderId` property. Count `ReservationAdded` and `ReservationCancelled` facts appended **to the rider**, not trip events grouped by a payload property. `Handle` selects each source separately:

```csharp
public Result<IEnumerable<EventForEventSourceId>, ValidationResult> Handle(
    [LookUpBy(nameof(ReserveSeat.TripId))] TripCapacity? stock,
    [LookUpBy(nameof(ReserveSeat.RiderId))] RiderReservations? reservations)
{
    if (stock is not { Available: > 0 })
        return ValidationResult.Error("The trip has no seats left.", [nameof(TripId)]);
    if (reservations is { Active: >= 3 })
        return ValidationResult.Error("The rider has reached the reservation limit.", [nameof(RiderId)]);
    // return the events described below
}
```

Return both events in one `IEnumerable<EventForEventSourceId>` batch: `SeatReserved` to the trip and `ReservationAdded` to the rider. Under `On`, a conflicting change to either guarded source refuses the batch. A lookup does not make a payload-keyed projection protectable.

## Where does the lookup key come from?

- Bind the injected model's key: the command's source key when it identifies the model; otherwise `[LookUpBy(nameof(Property))]` for another command property, or `[LookUpBy<CallerSubject>]` in `Handle` for the authenticated subject.
- For a key on another protected model in the same member, use `[LookUpBy("order", nameof(OrderSummary.CustomerId))]`. The property must match the target key type; both reads are guarded under `On`.

A null or blank secondary scalar key gives a nullable model parameter `null` without a read or guard. A valid key with no instance still keeps its guard: if no matching event exists yet, the first matching append by someone else refuses this one. For required keys, reject blanks before invocation if you need a field message: acquisition can fail before `Handle` runs.

## Last resort: a manual decision read

Under `On`, choose `IDecisionReads` only when the command's source key and the `[LookUpBy]` forms above cannot express the lookup: the key is computed by a service (such as a hash), only an application service can supply it, or the model's stream is not the command's route. Name the missing binding or route in a code comment. In review, a manual reader for a key that a command property, the caller or a sibling model already supplies is a finding; ask for the injected model. A missing instance or a failed acquisition is never a reason to retry through a manual reader: it does not change what the binding can express.

Resolve the key or route in `Handle` and await the injected `IDecisionReads`. Use `Get<T>(key)` for a source-scoped model. For a per-stream model, use `Get<T>(eventSourceId, eventStreamType, eventStreamId, eventSourceType)`, always passing the declaration's event source type and stream type for an `[EventStream<TSource>]` model (an omitted or different value is refused with `StreamScopeDoesNotMatchReadModel`); a key-only read of a per-stream model is refused with `ReadModelRequiresStreamScope`.

Keep the reader in `Handle`; never move it into `Provide()` to silence `ARCCHR0040`. `ARCCHR0040` is Info only: it has no code fix and changes no runtime behavior. Suppress it only around that declaration (`#pragma warning disable ARCCHR0040` … `restore`), with a concrete reason and a link to the issue tracking the missing binding; never project-wide. Suppression does not waive concurrency, authorization or acquisition-failure handling.
