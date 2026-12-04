// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_ObserverSubscriberExtensions.when_calling_the_subscriber;

public class and_the_subscriber_reports_failure : Specification
{
    readonly subscriber_call_measurements _telemetry = new();
    IObserverSubscriber _subscriber;
    ObserverSubscriberResult _result;

    void Establish()
    {
        _subscriber = Substitute.For<IObserverSubscriber>();
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Failed(EventSequenceNumber.First));
    }

    async Task Because() => _result = await _subscriber.OnNextWithin(TimeSpan.Zero, "partition", [], new(null), _telemetry.Measurement, CancellationToken.None);

    void Destroy() => _telemetry.Dispose();

    [Fact] void should_keep_the_failure_result() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_record_the_duration_as_failed() => _telemetry.Outcomes.Single().ShouldEqual("failed");
}
