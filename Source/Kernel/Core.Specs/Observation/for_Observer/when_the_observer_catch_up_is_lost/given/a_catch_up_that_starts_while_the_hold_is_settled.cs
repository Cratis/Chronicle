// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost.given;

/// <summary>
/// The jobs were read while the first catch-up was stopped. Another one is acquired before the waiting partition gets its own.
/// </summary>
public class a_catch_up_that_starts_while_the_hold_is_settled : a_superseded_catch_up_that_is_still_live
{
    protected bool _heldAfterTheFirstPass;
    protected int _startedInTheFirstPass;

    void Establish() => HasUnfinishedSteps(new HandleEventsForPartitionState { Partition = _waitingPartition });

    protected async Task SettleWhileACatchUpStarts(Action started)
    {
        await SupersedeTheCatchUp(JobStatus.Stopped);

        var hasStarted = false;
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), (EventSourceId)_waitingPartition)
            .Returns(async _ =>
            {
                if (!hasStarted)
                {
                    hasStarted = true;
                    started();
                    await _observer.CatchUp();
                }

                return Result<EventSequenceNumber, GetSequenceNumberError>.Success(_waitingEvent);
            });

        await Settle();
        _heldAfterTheFirstPass = IsHeld;
        _startedInTheFirstPass = PartitionsCaughtUpFromTheWaitingEvent.Count();
    }
}
