// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_ObserverSubscriberExtensions;

public class when_recording_a_subscriber_call : Specification
{
    [Fact]
    public async Task should_tag_only_event_store_observer_type_and_outcome()
    {
        using var telemetry = new subscriber_call_measurements();
        var subscriber = SubscriberReturning(new(ObserverSubscriberState.Ok, EventSequenceNumber.First, [], string.Empty));

        await subscriber.OnNextWithin(TimeSpan.Zero, "some-partition", [], new(null), telemetry.Measurement, CancellationToken.None);

        var sample = telemetry.Measurements.Single();
        sample.Unit.ShouldEqual("s");
        (sample.Duration >= 0).ShouldBeTrue();
        sample.Tags.Count.ShouldEqual(3);
        sample.Tags["cratis.event_store.name"].ShouldEqual("spec-store");
        sample.Tags["cratis.observer.type"].ShouldEqual("reactor");
        sample.Tags["cratis.chronicle.observer.subscriber_call.outcome"].ShouldEqual("ok");
    }

    [Theory]
    [InlineData(ObserverSubscriberState.Ok, "ok")]
    [InlineData(ObserverSubscriberState.Failed, "failed")]
    [InlineData(ObserverSubscriberState.Disconnected, "disconnected")]
    [InlineData(ObserverSubscriberState.Deferred, "deferred")]
    [InlineData(ObserverSubscriberState.None, "unknown")]
    public async Task should_map_to_its_outcome(ObserverSubscriberState state, string expected)
    {
        using var telemetry = new subscriber_call_measurements();
        var answer = new ObserverSubscriberResult(state, EventSequenceNumber.First, [], string.Empty);
        var subscriber = SubscriberReturning(answer);

        var result = await subscriber.OnNextWithin(TimeSpan.Zero, "some-partition", [], new(null), telemetry.Measurement, CancellationToken.None);

        result.ShouldEqual(answer);
        telemetry.Outcomes.Single().ShouldEqual(expected);
    }

    [Fact]
    public async Task should_return_the_answer_even_if_the_listener_throws()
    {
        using var telemetry = new subscriber_call_measurements(throw_on_measurement: true);
        var answer = ObserverSubscriberResult.Ok(EventSequenceNumber.First);
        var subscriber = SubscriberReturning(answer);

        var result = await subscriber.OnNextWithin(TimeSpan.Zero, "some-partition", [], new(null), telemetry.Measurement, CancellationToken.None);

        result.ShouldEqual(answer);
        telemetry.Outcomes.Single().ShouldEqual("ok");
    }

    [Fact]
    public async Task should_throw_the_timeout_even_if_the_listener_throws()
    {
        using var telemetry = new subscriber_call_measurements(throw_on_measurement: true);
        var subscriber = Substitute.For<IObserverSubscriber>();
        subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(Task.FromException<ObserverSubscriberResult>(new TimeoutException()));

        var result = await Catch.Exception(() => subscriber.OnNextWithin(TimeSpan.FromMinutes(1), "some-partition", [], new(null), telemetry.Measurement, CancellationToken.None));

        result.ShouldBeOfExactType<SubscriberResponseTimedOut>();
        telemetry.Outcomes.Single().ShouldEqual("response_timed_out");
    }

    static IObserverSubscriber SubscriberReturning(ObserverSubscriberResult answer)
    {
        var subscriber = Substitute.For<IObserverSubscriber>();
        subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(answer);
        return subscriber;
    }
}
