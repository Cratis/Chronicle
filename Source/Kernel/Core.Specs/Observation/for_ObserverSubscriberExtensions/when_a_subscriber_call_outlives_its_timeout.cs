// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics.Load;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.for_ObserverSubscriberExtensions;

public class when_a_subscriber_call_outlives_its_timeout : Specification
{
    readonly TaskCompletionSource _answer = new();
    KernelLoad _load;
    Exception? _error;
    int _pendingWhileWaiting;
    int _pendingAfterTimeout;

    void Establish()
    {
        _load = new KernelLoad(Options.Create(new ChronicleOptions()), NullLogger<KernelLoad>.Instance, null, new ManualTimeProvider());
        var filter = new GrainCallLoadOutgoingFilter(_load);
        var context = Substitute.For<IOutgoingGrainCallContext>();
        context.InterfaceMethod.Returns(typeof(IObserver).GetMethods(BindingFlags.Public | BindingFlags.Instance)[0]);
        context.TargetId.Returns(GrainId.Create("observer", "observer-id#the-store#the-namespace#event-log"));
        context.Invoke().Returns(_ => _answer.Task);

        var subscriber = Substitute.For<IObserverPageSubscriber>();
        subscriber.OnNextPage(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(_ =>
        {
            // The grain call filter runs as the call is made, in the flow of the caller.
            var call = filter.Invoke(context);
            _pendingWhileWaiting = _load.Report().Grains.Single().Pending;
            return call.ContinueWith(_ => ObserverSubscriberResult.Ok(EventSequenceNumber.Unavailable), TaskScheduler.Default);
        });
        _subscriber = subscriber;
    }

    IObserverPageSubscriber _subscriber;

    async Task Because()
    {
        _error = await Catch.Exception(() => _subscriber.OnNextPageWithin(TimeSpan.FromMilliseconds(1), [], new(null)));
        _pendingAfterTimeout = _load.Report().Grains.Single().Pending;
    }

    void Destroy() => _answer.TrySetResult();

    [Fact] void should_have_counted_the_call_while_waiting() => _pendingWhileWaiting.ShouldEqual(1);
    [Fact] void should_report_the_named_timeout() => _error.ShouldBeOfExactType<SubscriberCallTimedOut>();
    [Fact] void should_stop_counting_the_abandoned_call_as_pending() => _pendingAfterTimeout.ShouldEqual(0);
}
