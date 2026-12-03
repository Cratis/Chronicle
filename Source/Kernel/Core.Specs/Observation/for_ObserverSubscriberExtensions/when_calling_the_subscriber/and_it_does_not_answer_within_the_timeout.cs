// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics.Load;

namespace Cratis.Chronicle.Observation.for_ObserverSubscriberExtensions.when_calling_the_subscriber;

/// <summary>
/// The caller stops waiting and says so in terms of the subscriber rather than the transport, so the failure that
/// gets recorded classifies as a timeout instead of looking like the observer being wrong.
/// </summary>
public class and_it_does_not_answer_within_the_timeout : Specification
{
    /// <summary>
    /// The smallest positive timeout there is, so the specification never waits on the clock for a result it already
    /// knows: the subscriber below never answers, so the timeout always wins and there is nothing to race.
    /// </summary>
    static readonly TimeSpan _timeout = TimeSpan.FromMilliseconds(1);

    /// <summary>
    /// Slow on purpose - infinitely so - because giving up on it is the behavior under test.
    /// </summary>
    readonly TaskCompletionSource<ObserverSubscriberResult> _neverAnswers = new();
    readonly PendingCallSubject _subject = new("observer-id", ObserverType.Reactor, "subject-store", "subject-namespace");
    readonly subscriber_call_measurements _telemetry = new();
    IObserverSubscriber _subscriber;
    Exception _thrown;

    void Establish()
    {
        _subscriber = Substitute.For<IObserverSubscriber>();
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(_neverAnswers.Task);
    }

    async Task Because() => _thrown = await Catch.Exception(() =>
        _subscriber.OnNextWithin(_timeout, "some-partition", [], new ObserverSubscriberContext(null), _telemetry.Measurement with { Subject = _subject }, CancellationToken.None));

    void Destroy()
    {
        _neverAnswers.TrySetCanceled();
        _telemetry.Dispose();
    }

    [Fact] void should_give_up_on_the_subscriber() => _thrown.ShouldBeOfExactType<SubscriberCallTimedOut>();
    [Fact] void should_carry_the_observer_identity() => ((SubscriberCallTimedOut)_thrown).Subject.ShouldEqual(_subject);
    [Fact] void should_keep_the_message_unchanged() => _thrown.Message.ShouldEqual(new SubscriberCallTimedOut("some-partition", _timeout).Message);
    [Fact] void should_classify_as_a_timeout() => _thrown.ToFailureKind().ShouldEqual(FailureKind.Timeout);
    [Fact] void should_record_the_duration_as_timed_out() => _telemetry.Outcomes.Single().ShouldEqual("timed_out");
}
