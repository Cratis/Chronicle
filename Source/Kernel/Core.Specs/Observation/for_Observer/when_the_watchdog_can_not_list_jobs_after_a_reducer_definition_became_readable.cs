// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_the_watchdog_can_not_list_jobs_after_a_reducer_definition_became_readable : given.an_observer_with_an_ownerless_partition_replay
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_settle_the_hold_once_the_jobs_can_be_listed_again(bool listingThrows)
    {
        var definitionsAreReadable = false;
        _eventStoreStorage.Reducers.GetAll().Returns(_ => definitionsAreReadable
            ? Task.FromResult<IEnumerable<ReducerDefinition>>([])
            : Task.FromException<IEnumerable<ReducerDefinition>>(new InvalidOperationException()));
        await RouteAndRepair();

        definitionsAreReadable = true;
        var jobsAreReadable = false;
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(_ => (jobsAreReadable, listingThrows) switch
        {
            (true, _) => Task.FromResult(Catch<IImmutableList<JobState>>.Success(ImmutableList<JobState>.Empty)),
            (_, true) => Task.FromException<Catch<IImmutableList<JobState>>>(new InvalidOperationException()),
            _ => Task.FromResult(Catch<IImmutableList<JobState>>.Failed(new InvalidOperationException()))
        });
        await _observer.RunWatchdogAsync();
        _stateStorage.State.ReplayingPartitions.ShouldContain(_partition);
        Failed.ShouldBeEmpty();

        jobsAreReadable = true;
        await _observer.RunWatchdogAsync();

        Failed.Single().LastAttempt.SequenceNumber.ShouldEqual((EventSequenceNumber)46UL);
        _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    }
}
