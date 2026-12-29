// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replay_ends_with_unread_events;

public class and_the_origin_reports_again_while_the_partition_continues : given.an_observer_with_an_unfinished_replay
{
    Exception? _interrupted;
    ClaimEpoch _continuedEpoch;
    ObserverState _afterReport;

    async Task Establish()
    {
        OnlyUnreadPartition(20UL);
        _faultable.FailNextWriteOf(ObserverRunningState.Unknown, new IOException("Routing was not stored"));
        _interrupted = await FailToReportEndOfReplay();
        await Crash();
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<Routing>();
        await RunTimers();
        _continuedEpoch = new(_continued.Single().Request.OwnershipEpoch!.Value);
    }

    async Task Because()
    {
        await ReportEndOfReplay();
        await RunTimers();
        _afterReport = await _observer.GetState();
    }

    [Fact] void should_have_interrupted_the_first_report() => _interrupted.ShouldBeOfExactType<IOException>();
    [Fact] void should_keep_the_cursor_after_the_whole_replay() => _afterReport.NextEventSequenceNumber.ShouldEqual(_afterReplay);
    [Fact] void should_keep_the_continuation_in_flight() => _afterReport.PartitionClaims!.Single(_ => _.Partition == _partlyRead).Epoch.ShouldEqual(_continuedEpoch);
    [Fact] void should_not_start_another_continuation() => _continued.Count.ShouldEqual(1);
}
