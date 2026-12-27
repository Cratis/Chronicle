// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Storage.Sql.Jobs.for_jobs_storage.when_round_tripping;

public class incomplete_catch_up_partitions : given.a_jobs_database
{
    readonly IncompletePartition _partition = new("some-partition", 42UL, 10UL);
    JobStateWithLastHandledEvent _withPartition;
    JobStateWithLastHandledEvent _empty;
    JobStateWithLastHandledEvent _legacy;

    async Task Because()
    {
        _withPartition = await RoundTripJob(new JobStateWithLastHandledEvent { IncompletePartitions = [_partition] });
        _empty = await RoundTripJob(new JobStateWithLastHandledEvent { IncompletePartitions = [] });
        _legacy = await RoundTripJob(new JobStateWithLastHandledEvent { IncompletePartitions = [] }, nameof(JobStateWithLastHandledEvent.IncompletePartitions));
    }

    [Fact] void should_keep_the_incomplete_partition() => _withPartition.IncompletePartitions.ShouldEqual(new[] { _partition });
    [Fact] void should_keep_the_empty_list() => _empty.IncompletePartitions.ShouldBeEmpty();
    [Fact] void should_distinguish_an_older_state_without_the_list() => _legacy.IncompletePartitions.ShouldBeNull();
}
