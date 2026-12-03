// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Webhooks;

namespace Cratis.Chronicle.Observation.for_ObserverSubscriberExtensions;

public class when_a_webhook_delivery_is_cancelled_and_drained : Specification
{
    [Fact]
    public async Task should_record_cancelled_after_the_drain()
    {
        using var telemetry = new subscriber_call_measurements();
        var subscriber = Substitute.For<IWebhookObserverSubscriber>();
        var drainStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var drainFinished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromCanceled<ObserverSubscriberResult>(new CancellationToken(canceled: true)));
        subscriber.Drain().Returns(_ =>
        {
            drainStarted.SetResult();
            return drainFinished.Task;
        });

        var call = subscriber.OnNextWithin(TimeSpan.Zero, "some-partition", [], new(null), telemetry.Measurement, new CancellationToken(canceled: true));
        try
        {
            await drainStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            telemetry.Measurements.Count.ShouldEqual(0);
        }
        finally
        {
            drainFinished.SetResult();
        }

        var error = await Catch.Exception(() => call);
        (error is OperationCanceledException).ShouldBeTrue();
        telemetry.Outcomes.Single().ShouldEqual("cancelled");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_preserve_a_classified_timeout(bool responseTimeout)
    {
        const string partition = "some-partition";
        var timeout = TimeSpan.FromSeconds(1);
        TimeoutException expected = responseTimeout
            ? new SubscriberResponseTimedOut(partition, TimeSpan.Zero, timeout, new TimeoutException())
            : new SubscriberCallTimedOut(partition, timeout);
        var subscriber = Substitute.For<IWebhookObserverSubscriber>();
        subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<ObserverSubscriberResult>(expected));

        var actual = await Catch.Exception(() => subscriber.OnNextWithin(timeout, partition, [], new(null), CancellationToken.None));

        Assert.Same(expected, actual);
    }
}
