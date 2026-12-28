// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

[PerFactSpecificationLifecycle]
public class when_reporting_several_futures : given.futures_that_can_be_parked
{
    [Fact]
    public async Task should_report_at_most_one_batch_per_event_and_the_oldest_first()
    {
        _parking = ParkingWith(enabled: true, batchSize: 2);
        CreateStep();
        var youngest = AddWaiting(1, _parkAge);
        var oldest = AddWaiting(2, _parkAge * 3);
        var middle = AddWaiting(3, _parkAge * 2);

        await Handle(_parentEventType);
        Ids().ShouldEqual([oldest.Id, middle.Id]);

        await Handle(_parentEventType);
        Ids().ShouldEqual([oldest.Id, middle.Id, youngest.Id]);
    }

    [Fact]
    public async Task should_stop_at_a_refused_one_and_not_report_it_again_before_the_interval()
    {
        _accepts = false;
        var older = AddWaiting(1, _parkAge * 2);
        var younger = AddWaiting(2, _parkAge);

        await Handle(_parentEventType);
        Ids().ShouldEqual([older.Id]);

        await Handle(_parentEventType);
        await Handle(_parentEventType);
        Ids().ShouldEqual([older.Id, younger.Id]);

        _clock.Advance(_reprobeInterval);
        await Handle(_parentEventType);
        Ids().ShouldEqual([older.Id, younger.Id, older.Id]);
    }

    [Fact]
    public async Task should_not_fail_the_event_when_a_report_fails()
    {
        _projectionFutures.ReportRetryFailed(Arg.Any<ProjectionFutureId>(), Arg.Any<EventSequenceId>()).Returns(Task.FromException<bool>(new TimeoutException()));
        AddWaiting(1, _parkAge);

        await Handle(_parentEventType);
        await Handle(_parentEventType);

        await _projectionFutures.Received(1).ReportRetryFailed(Arg.Any<ProjectionFutureId>(), Arg.Any<EventSequenceId>());
        _tracker.HasPending.ShouldBeTrue();
    }

    ProjectionFutureId[] Ids() => [.. _reported.Select(report => report.Id)];
}
