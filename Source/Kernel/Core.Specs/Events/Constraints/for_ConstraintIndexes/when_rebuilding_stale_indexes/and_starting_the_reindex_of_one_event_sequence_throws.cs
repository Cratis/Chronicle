// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Monads;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintIndexes.when_rebuilding_stale_indexes;

/// <summary>
/// A registration asks for these rebuilds only once, so a sequence that is skipped here keeps a stale index.
/// </summary>
public class and_starting_the_reindex_of_one_event_sequence_throws : given.an_event_store_with_a_log_and_an_outbox
{
    InvalidOperationException _failure;

    void Establish()
    {
        _failure = new InvalidOperationException();
        _jobsManager
            .Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Is<ReindexConstraintsRequest>(request => request.EventSequenceId == EventSequenceId.Log))
            .Returns(Task.FromException<Result<JobId, StartJobError>>(_failure));
    }

    async Task Because() => await _constraintIndexes.RebuildStaleIndexes(_eventStore, [], [UniqueEmail()]);

    [Fact] void should_still_reindex_the_other_event_sequence() => _startedReindexes.Exists(request => request.EventSequenceId == EventSequenceId.Outbox).ShouldBeTrue();
    [Fact] void should_log_the_event_sequence_that_failed() => _logger.Entries.Any(entry =>
        entry.Level == LogLevel.Error &&
        entry.Exception == _failure &&
        entry.State.Any(field => field.Key == "EventSequenceId" && Equals(field.Value, EventSequenceId.Log))).ShouldBeTrue();
}
