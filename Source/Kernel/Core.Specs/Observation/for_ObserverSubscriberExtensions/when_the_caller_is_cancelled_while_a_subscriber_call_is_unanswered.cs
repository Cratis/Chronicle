// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics.Load;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.for_ObserverSubscriberExtensions;

public class when_the_caller_is_cancelled_while_a_subscriber_call_is_unanswered : Specification
{
    readonly TaskCompletionSource _answer = new();
    KernelLoad _load;
    IObserverPageSubscriber _subscriber;
    CancellationToken _callerToken;
    Exception? _error;
    int _pendingWhileWaiting;
    int _pendingAfterCancellation;

    void Establish()
    {
        _load = new KernelLoad(Options.Create(new ChronicleOptions()), NullLogger<KernelLoad>.Instance, null, new ManualTimeProvider());
        var filter = new GrainCallLoadOutgoingFilter(_load);
        var context = Substitute.For<IOutgoingGrainCallContext>();
        context.InterfaceMethod.Returns(typeof(IObserver).GetMethods(BindingFlags.Public | BindingFlags.Instance)[0]);
        context.TargetId.Returns(GrainId.Create("observer", "observer-id#the-store#the-namespace#event-log"));
        context.Invoke().Returns(_ => _answer.Task);

        _subscriber = Substitute.For<IObserverPageSubscriber>();
        _subscriber.OnNextPage(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(async _ =>
        {
            await filter.Invoke(context);
            return ObserverSubscriberResult.Ok(EventSequenceNumber.Unavailable);
        });
    }

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource();
        _callerToken = cancellation.Token;
        var wait = _subscriber.OnNextPageWithin(TimeSpan.Zero, [], new(null), _callerToken);
        _pendingWhileWaiting = _load.Report().Grains.Single().Pending;
        await cancellation.CancelAsync();
        _error = await Catch.Exception(() => wait);
        _pendingAfterCancellation = _load.Report().Grains.Single().Pending;
    }

    void Destroy() => _answer.TrySetResult();

    [Fact] void should_have_counted_the_call_while_waiting() => _pendingWhileWaiting.ShouldEqual(1);
    [Fact] void should_rethrow_the_cancellation() => (_error is OperationCanceledException cancellation && cancellation.CancellationToken == _callerToken).ShouldBeTrue();
    [Fact] void should_stop_counting_the_call_as_pending() => _pendingAfterCancellation.ShouldEqual(0);
}
