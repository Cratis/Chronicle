// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_ObserverSubscriberExtensions;

public class when_the_dispatch_throws_synchronously : Specification
{
    [Fact]
    public async Task should_record_the_duration_as_failed()
    {
        using var telemetry = new subscriber_call_measurements();
        var subscriber = Substitute.For<IObserverSubscriber>();
        var failure = new InvalidOperationException();
        subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns<Task<ObserverSubscriberResult>>(_ => throw failure);

        var error = await Catch.Exception(() => subscriber.OnNextWithin(TimeSpan.Zero, "some-partition", [], new(null), telemetry.Measurement, CancellationToken.None));

        error.ShouldEqual(failure);
        telemetry.Outcomes.Single().ShouldEqual("failed");
    }
}
