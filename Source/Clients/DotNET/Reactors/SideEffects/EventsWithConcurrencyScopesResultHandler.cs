// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.Reactors.SideEffects;

/// <summary>
/// Handles <see cref="EventsWithConcurrencyScopes"/> returned from a reactor handler method by appending its events
/// and concurrency scopes as one operation.
/// </summary>
[Singleton]
public class EventsWithConcurrencyScopesResultHandler : IReactorSideEffectHandler
{
    /// <inheritdoc/>
    public bool CanHandle(ReactorContext reactorContext, object value) =>
        value is EventsWithConcurrencyScopes;

    /// <inheritdoc/>
    public bool CanHandle(ReactorContext reactorContext, IEventStore eventStore, object value) =>
        value is EventsWithConcurrencyScopes;

    /// <inheritdoc/>
    public async Task<Result<ReactorSideEffectFailure>> Handle(ReactorContext reactorContext, IEventStore eventStore, object value)
    {
        var eventsWithConcurrencyScopes = (EventsWithConcurrencyScopes)value;
        if (eventsWithConcurrencyScopes.Events.Count == 0)
        {
            return Result.Success<ReactorSideEffectFailure>();
        }

        var result = eventStore.EventLog is EventSequence sequence
            ? await sequence.AppendManyReturnedEvents(reactorContext, eventsWithConcurrencyScopes.Events, eventsWithConcurrencyScopes.Entries)
            : await AppendToCustomEventLog(reactorContext, eventStore, eventsWithConcurrencyScopes);

        if (!result.IsSuccess)
        {
            return Result.Failed(ReactorSideEffectFailure.FromAppendResult(
                result,
                eventsWithConcurrencyScopes.Events.Select(_ => _.EventSourceId),
                reactorContext));
        }

        return Result.Success<ReactorSideEffectFailure>();
    }

    static Task<AppendManyResult> AppendToCustomEventLog(ReactorContext context, IEventStore store, EventsWithConcurrencyScopes batch)
    {
        var events = ReactorEffectKeys.Apply(context, store, batch.Events.ToList());
        return batch.Entries.GroupBy(_ => _.Key).Any(_ => _.Count() > 1)
            ? store.EventLog.AppendMany(events, null, null, batch.Entries)
            : store.EventLog.AppendMany(events, concurrencyScopes: batch.Entries.ToDictionary(_ => _.Key, _ => _.Value));
    }
}
