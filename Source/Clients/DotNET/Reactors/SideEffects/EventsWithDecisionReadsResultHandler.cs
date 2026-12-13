// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.ReadModels;
using Cratis.Monads;

namespace Cratis.Chronicle.Reactors.SideEffects;

/// <summary>
/// Handles <see cref="EventsWithDecisionReads"/> returned from a reactor handler method by appending its events
/// guarded by its decision reads.
/// </summary>
[Singleton]
public class EventsWithDecisionReadsResultHandler : IReactorSideEffectHandler
{
    /// <inheritdoc/>
    public bool CanHandle(ReactorContext reactorContext, object value) =>
        value is EventsWithDecisionReads;

    /// <inheritdoc/>
    public bool CanHandle(ReactorContext reactorContext, IEventStore eventStore, object value) =>
        value is EventsWithDecisionReads;

    /// <inheritdoc/>
    public async Task<Result<ReactorSideEffectFailure>> Handle(ReactorContext reactorContext, IEventStore eventStore, object value)
    {
        var eventsWithDecisionReads = (EventsWithDecisionReads)value;
        if (eventsWithDecisionReads.Events.Count == 0)
        {
            return Result.Success<ReactorSideEffectFailure>();
        }

        var events = ReactorEffectKeys.Apply(reactorContext, eventStore, eventsWithDecisionReads.Events.ToList());
        var result = await eventStore.EventLog.AppendMany(events, eventsWithDecisionReads.GuardedBy);
        if (!result.IsSuccess)
        {
            return Result.Failed(ReactorSideEffectFailure.FromAppendResult(
                result,
                events.Select(_ => _.EventSourceId),
                reactorContext));
        }

        return Result.Success<ReactorSideEffectFailure>();
    }
}
