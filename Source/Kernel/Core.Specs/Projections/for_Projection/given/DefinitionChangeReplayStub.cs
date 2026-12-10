// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Projections.for_Projection.given;

/// <summary>
/// Stands in for an observer that is subscribed with a given set of event types: it starts a replay for a definition
/// change only when the caller expects exactly those event types, and otherwise reports that the subscription does not match.
/// </summary>
public static class DefinitionChangeReplayStub
{
    /// <summary>
    /// Makes the observer subscribed with the event types.
    /// </summary>
    /// <param name="observer">The observer substitute.</param>
    /// <param name="eventTypes">The event types the observer is subscribed with.</param>
    /// <returns>The change ids of the replays the observer started, in order.</returns>
    public static List<string> SubscribedWith(IObserver observer, IEnumerable<EventType> eventTypes)
    {
        var subscribed = eventTypes.Select(_ => _.Id).ToHashSet();
        var started = new List<string>();
        observer.ReplayForDefinitionChange(Arg.Any<DefinitionChangeReplayRequest>()).Returns(call =>
        {
            var request = call.Arg<DefinitionChangeReplayRequest>();
            if (!subscribed.SetEquals(request.EventTypeIds))
            {
                return Task.FromResult(new DefinitionChangeReplay(DefinitionChangeReplayOutcome.SubscriptionDoesNotMatch, JobId.NotSet, request.ChangeId));
            }

            started.Add(request.ChangeId);
            return Task.FromResult(new DefinitionChangeReplay(DefinitionChangeReplayOutcome.Started, JobId.New(), request.ChangeId));
        });
        return started;
    }
}
