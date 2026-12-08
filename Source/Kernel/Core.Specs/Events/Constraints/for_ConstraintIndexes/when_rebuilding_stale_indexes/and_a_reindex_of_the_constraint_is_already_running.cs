// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintIndexes.when_rebuilding_stale_indexes;

/// <summary>
/// A reindex already rebuilding the constraint is left to finish; a second one would reopen appends while the first still rebuilds.
/// </summary>
public class and_a_reindex_of_the_constraint_is_already_running : given.an_event_store_with_a_log_and_an_outbox
{
    void Establish() => _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(ImmutableList.Create(new JobState
    {
        Status = JobStatus.Running,
        Request = new ReindexConstraintsRequest(EventSequenceId.Log, [new ConstraintDefinitionChange("UniqueEmail", true, [])])
    }));

    async Task Because() => await _constraintIndexes.RebuildStaleIndexes(
        _eventStore,
        [],
        [UniqueEmail(EventSequenceId.Log)]);

    [Fact] void should_not_start_another_reindex() => _startedReindexes.ShouldBeEmpty();
}
