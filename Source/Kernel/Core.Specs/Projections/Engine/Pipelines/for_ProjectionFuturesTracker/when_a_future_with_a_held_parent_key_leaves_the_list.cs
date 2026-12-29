// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionFuturesTracker;

public class when_a_future_with_a_held_parent_key_leaves_the_list : Specification
{
    readonly ProjectionFuturesTracker _tracker = new();
    readonly ProjectionFuture _resolved = Future(1);
    readonly ProjectionFuture _waiting = Future(2);
    readonly HeldFutureAttempt _attempt = new(new Key("parent", ArrayIndexers.NoIndexers), DateTimeOffset.UnixEpoch);

    void Establish()
    {
        var view = _tracker.Update(new ProjectionFuturesStamp(Guid.Empty, 1), [_resolved, _waiting]);
        view.Hold(_resolved, _attempt);
        view.Hold(_waiting, _attempt);
    }

    void Because() => _tracker.Update(new ProjectionFuturesStamp(Guid.Empty, 2), [_waiting]);

    [Fact] void should_drop_the_attempt_of_the_future_that_left() => _tracker.View.AttemptFor(_resolved).ShouldBeNull();
    [Fact] void should_keep_the_attempt_and_its_read_time_for_the_waiting_future() => _tracker.View.AttemptFor(_waiting).ShouldEqual(_attempt);

    static ProjectionFuture Future(ulong sequenceNumber) => new(
        ProjectionFutureId.New(),
        new ProjectionId("projection"),
        AppendedEvent.EmptyWithEventSequenceNumber(sequenceNumber),
        PropertyPath.NotSet,
        new PropertyPath("children"),
        PropertyPath.NotSet,
        PropertyPath.NotSet,
        new Key(null!, ArrayIndexers.NoIndexers),
        DateTimeOffset.UtcNow);
}
