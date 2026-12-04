// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionFuturesTracker;

public class when_refreshed_concurrently : Specification
{
    const int Rounds = 2_000;
    ProjectionFuturesTracker _tracker;
    int _inconsistent;

    void Establish() => _tracker = new();

    void Because()
    {
        var activation = Guid.NewGuid();
        var writers = Enumerable.Range(0, 4).Select(writer => Task.Run(() =>
        {
            for (var round = 0; round < Rounds; round++)
            {
                var version = (writer * Rounds) + round;
                _tracker.Update(new ProjectionFuturesStamp(activation, version), [Future(version)]);
            }
        })).ToArray();
        var reader = Task.Run(() =>
        {
            while (!writers.All(writer => writer.IsCompleted))
            {
                var view = _tracker.View;
                if (view.Stamp is not null && view.Futures.Single().Event.Context.SequenceNumber != (ulong)view.Stamp.Version)
                {
                    Interlocked.Increment(ref _inconsistent);
                }
            }
        });
        Task.WaitAll([.. writers, reader]);
    }

    [Fact] void should_never_expose_a_stamp_with_another_list() => _inconsistent.ShouldEqual(0);

    static ProjectionFuture Future(int sequence) => new(
        ProjectionFutureId.New(),
        new ProjectionId("projection"),
        AppendedEvent.EmptyWithEventSequenceNumber((ulong)sequence),
        PropertyPath.NotSet,
        new PropertyPath("children"),
        PropertyPath.NotSet,
        PropertyPath.NotSet,
        new Key("parent", ArrayIndexers.NoIndexers),
        DateTimeOffset.UtcNow);
}
