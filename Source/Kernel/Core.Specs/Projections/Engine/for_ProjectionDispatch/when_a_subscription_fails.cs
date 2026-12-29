// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Dynamic;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionDispatch;

public class when_a_subscription_fails : Specification
{
    readonly OperationCanceledException _cancelled = new();
    readonly List<string> _called = [];
    Subject<ProjectionEventContext> _subject;
    Exception? _failure;
    Exception? _secondError;
    string[] _calledForFirst;
    string[] _calledForSecond;

    void Establish()
    {
        _subject = new();
        Subscribe("first", () => _failure is null ? throw _cancelled : 0);
        Subscribe("second", () => _failure is null ? throw new InvalidOperationException() : 0);
    }

    void Because()
    {
        _failure = Catch.Exception(() => Send(1));
        _calledForFirst = [.. _called];
        _called.Clear();
        _secondError = Catch.Exception(() => Send(2));
        _calledForSecond = [.. _called];
    }

    void Destroy() => _subject.Dispose();

    [Fact] void should_throw_the_failure_as_it_is() => ReferenceEquals(_failure, _cancelled).ShouldBeTrue();
    [Fact] void should_not_call_the_subscriptions_after_it() => _calledForFirst.ShouldContainOnly("first");
    [Fact] void should_call_every_subscription_for_the_next_event() => _calledForSecond.ShouldContainOnly("first", "second");
    [Fact] void should_not_fail_the_next_event() => _secondError.ShouldBeNull();

    void Subscribe(string name, Func<int> callback) => _subject.Subscribe(ProjectionDispatch.Guard(_ =>
    {
        _called.Add(name);
        callback();
    }));

    void Send(ulong sequenceNumber)
    {
        var @event = new AppendedEvent(EventContext.EmptyWithEventSourceId("order") with { SequenceNumber = sequenceNumber }, new { }.AsExpandoObject());
        var context = ProjectionEventContext.Empty(new ObjectComparer(), @event);
        context.Dispatch.Send(_subject, context);
    }
}
