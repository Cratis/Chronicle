// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.Sql.Jobs.for_jobs_storage.when_round_tripping;

public class incomplete_catch_up_partitions : given.a_jobs_database
{
    readonly IncompletePartition _partition = new("some-partition", 42UL, 10UL);
    JobStateWithLastHandledEvent _withPartition;
    JobStateWithLastHandledEvent _empty;
    JobStateWithLastHandledEvent _legacy;

    async Task Because()
    {
        var request = new CatchUpObserverRequest(new("observer", "event-store", "namespace", EventSequenceId.Log), ObserverType.Reactor, 10UL, []);
        _jobTypes.GetRequestClrTypeFor(Arg.Any<JobType>())
            .Returns(Result.Success<Type, IJobTypes.GetRequestClrTypeForError>(typeof(CatchUpObserverRequest)));

        _withPartition = await RoundTripJob(new JobStateWithLastHandledEvent { Request = request, IncompletePartitions = [_partition] });
        _empty = await RoundTripJob(new JobStateWithLastHandledEvent { Request = request, IncompletePartitions = [] });
        _legacy = await RoundTripJob(new JobStateWithLastHandledEvent { Request = request, IncompletePartitions = [] }, nameof(JobStateWithLastHandledEvent.IncompletePartitions));
    }

    [Fact] void should_keep_the_incomplete_partition() => _withPartition.IncompletePartitions.ShouldEqual(_partition);
    [Fact] void should_keep_the_empty_list() => _empty.IncompletePartitions.ShouldBeEmpty();
    [Fact] void should_distinguish_an_older_state_without_the_list() => _legacy.IncompletePartitions.ShouldBeNull();
}
