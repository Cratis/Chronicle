// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.System;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// Storage says one partition never got an event the cursor has passed. That takes a job of its own, started after the activation;
/// the cursor of the observer stays, so no other partition is read again.
/// </summary>
public class when_a_range_was_held_back_before_the_observer_was_released : given.a_dormant_client_observer
{
    ObserverState _whileActivating;
    int _jobsWhileActivating;

    protected override SemanticVersion ReleaseWhenWaking => ClusterReleaseBoundary.HeldBackDeliveries;

    int PartitionJobs => _jobsManager.ReceivedCalls().Count(call => call.GetArguments().FirstOrDefault() is CatchUpObserverPartitionRequest);

    void Establish()
    {
        Append(EventAt(0), EventAt(1, "other"));
        _stateStorage.State = _stateStorage.State with
        {
            NextEventSequenceNumber = 2UL,
            HeldBackDeliveries = [new HeldBackPartition("partition", 0UL, 0UL)]
        };
    }

    async Task Because()
    {
        await Wake();
        _whileActivating = _stateStorage.State;
        _jobsWhileActivating = PartitionJobs;
        await FinishWake();
    }

    [Fact] void should_not_start_a_job_inside_the_activation() => _jobsWhileActivating.ShouldEqual(0);
    [Fact] void should_keep_the_cursor_where_it_was_inside_the_activation() => _whileActivating.NextEventSequenceNumber.Value.ShouldEqual(2UL);
    [Fact] void should_keep_the_range_in_storage_inside_the_activation() => _whileActivating.HeldBackDeliveries!.Select(_ => _.First.Value).ShouldContainOnly(0UL);
    [Fact] void should_not_deliver_anything_live() => _delivered.Count.ShouldEqual(0);
    [Fact] void should_catch_up_the_partition_from_the_range() => _jobsManager.Received(1)
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key.Equals((Concepts.Keys.Key)"partition") && _.FromSequenceNumber.Value == 0UL));
}
