// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_ObserverSubscriberExtensions.when_calling_the_subscriber;

public class and_the_caller_is_cancelled : Specification
{
    [Fact]
    public async Task should_record_the_duration_as_cancelled()
    {
        using var telemetry = new subscriber_call_measurements();
        var subscriber = Substitute.For<IObserverSubscriber>();
        var neverAnswers = new TaskCompletionSource<ObserverSubscriberResult>();
        subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(neverAnswers.Task);
        var cancellation = new CancellationToken(canceled: true);

        var error = await Catch.Exception(() => subscriber.OnNextWithin(TimeSpan.Zero, "some-partition", [], new(null), telemetry.Measurement, cancellation));
        neverAnswers.TrySetCanceled();

        (error is OperationCanceledException).ShouldBeTrue();
        telemetry.Outcomes.Single().ShouldEqual("cancelled");
    }
}
