// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.given;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

/// <summary>
/// The reads of one pass hold back live delivery, so they share one time limit: after one failed, the others wait for the next pass.
/// </summary>
public class and_the_read_model_can_not_be_read_at_first : given.a_reducer_partition_waiting_for_the_observer_catch_up
{
    static readonly Key _anotherWaitingPartition = "another-waiting-partition";
    readonly DeliveryClock _clock = new();
    TaskCompletionSource<LastHandledPosition> _neverRead = new();

    public and_the_read_model_can_not_be_read_at_first()
    {
        _clock.Advance(DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch);
        _timeProvider = _clock;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_keep_the_holds_and_settle_them_on_the_retry(bool timesOut)
    {
        await HoldForTheSameCatchUp([_anotherWaitingPartition]);
        _sink.GetLastHandledPosition(Arg.Any<Key>()).Returns(_ => timesOut ? ReadThatTimesOut() : Task.FromException<LastHandledPosition>(new IOException("The read model is unavailable")));
        await LoseTheCatchUpAndRestart();

        ReadsOfThePosition.ShouldEqual(1);
        _jobs.ShouldBeEmpty();
        PartitionsCaughtUpFromTheWaitingEvent.ShouldBeEmpty();
        Stored.CatchingUpPartitions.ShouldContain(_waitingPartition);
        Stored.CatchingUpPartitions.ShouldContain(_anotherWaitingPartition);

        _clock.TimerCreated = null;
        ReadModelIsAt(LastHandledPosition.At(_waitingEvent));
        await SettleAgain();

        Stored.ReplayingPartitions.ShouldContain(_waitingPartition);
        Stored.ReplayingPartitions.ShouldContain(_anotherWaitingPartition);
        Stored.CatchingUpPartitions.ShouldBeEmpty();
        _jobs.Count.ShouldEqual(2);
    }

    int ReadsOfThePosition => _sink.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(ISink.GetLastHandledPosition));

    Task<LastHandledPosition> ReadThatTimesOut()
    {
        _clock.TimerCreated = due => _clock.Advance(due);
        return _neverRead.Task;
    }
}
