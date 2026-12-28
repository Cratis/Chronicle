// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_receiving_a_page;

public class and_the_sink_refused_one_partition_before_the_client_was_called : given.a_page_subscriber
{
    void Establish()
    {
        _writeFailures.Add(new((Key)"second", 2UL) { IsRefusalOnly = true });
        _firstPipeline.ReducePage(Arg.Any<IReadOnlyList<ReducerContext>>(), Arg.Any<ReducerPageDelegate>(), Arg.Any<bool>()).Returns(async call =>
        {
            var admitted = call.Arg<IReadOnlyList<ReducerContext>>().Where(context => context.Key == (Key)"first");
            var results = await call.Arg<ReducerPageDelegate>()([.. admitted.Select(context => new ReducerPagePartition(context.Key, context.Events, null))]);
            return new ReducerPageOutcome(results, _notifications, _writeFailures);
        });
    }

    Task Because() => Deliver();

    [Fact] void should_not_count_as_a_failed_attempt() => ResultFor("second").IsRefusalOnly.ShouldBeTrue();
    [Fact] void should_retry_from_the_refused_event() => ResultFor("second").FailedAt.Value.ShouldEqual(2UL);
    [Fact] void should_handle_the_other_partition() => ResultFor("first").State.ShouldEqual(ObserverSubscriberState.Ok);
}
