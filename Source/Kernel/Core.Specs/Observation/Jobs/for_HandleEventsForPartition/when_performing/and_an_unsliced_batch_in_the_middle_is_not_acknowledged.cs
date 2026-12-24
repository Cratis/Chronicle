// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_an_unsliced_batch_in_the_middle_is_not_acknowledged : given.a_client_without_page_delivery
{
    HandleEventsForPartitionResult _progress;

    void Establish()
    {
        _answer = (events, call) => Task.FromResult(call == 2
            ? new ObserverSubscriberResult(ObserverSubscriberState.None, EventSequenceNumber.Unavailable, [], string.Empty)
            : ObserverSubscriberResult.Ok(events[^1]));
        Deliver(typeof(IReactorObserverSubscriber), EventOfSize(10));
        var batch = 0;
        _eventCursor.MoveNext().Returns(_ => Task.FromResult(++batch <= 3));
        _eventCursor.Current.Returns(_ => new[] { EventOfSize((ulong)(batch * 10)) });
    }

    async Task Because()
    {
        var result = await _jobStep.InvokePerformStep(_performState);
        result.TryGetResult(out var stepResult).ShouldBeTrue();
        stepResult.TryGetError(out _).ShouldBeFalse();
        _progress = HandleEventsStepResults.ReadProgress(stepResult, new())!;
    }

    [Fact] void should_continue_with_the_next_batch() => CallsAsText().ShouldEqual("10|20|30");
    [Fact] void should_not_prove_coverage() => _progress.AllReadEventsAcknowledged.ShouldBeFalse();
}
