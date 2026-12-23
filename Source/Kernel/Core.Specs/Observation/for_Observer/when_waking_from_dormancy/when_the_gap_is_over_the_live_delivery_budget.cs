// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The gap is within what a woken observer reads, but one partition has more events than live delivery takes at once, so a job owns
/// it. The partition before it is not delivered either: the catch-up reads both from the cursor.
/// </summary>
public class when_the_gap_is_over_the_live_delivery_budget : given.a_dormant_client_observer
{
    int _jobsWhileActivating;

    protected override int LiveDeliveryBudget => 2;

    int Jobs => _jobsManager.ReceivedCalls().Count(call => call.GetArguments().FirstOrDefault() is CatchUpObserverRequest or CatchUpObserverPartitionRequest);

    void Establish() => Append(EventAt(0, "small"), EventAt(1), EventAt(2), EventAt(3));

    async Task Because()
    {
        await Wake();
        _jobsWhileActivating = Jobs;
        await FinishWake();
    }

    [Fact] void should_not_start_a_job_inside_the_activation() => _jobsWhileActivating.ShouldEqual(0);
    [Fact] void should_not_deliver_part_of_the_gap() => _delivered.Count.ShouldEqual(0);
    [Fact] void should_keep_the_cursor_where_it_was() => _stateStorage.State.NextEventSequenceNumber.Value.ShouldEqual(0UL);
    [Fact] void should_catch_up_once() => CatchUpsStarted.ShouldEqual(1);
}
