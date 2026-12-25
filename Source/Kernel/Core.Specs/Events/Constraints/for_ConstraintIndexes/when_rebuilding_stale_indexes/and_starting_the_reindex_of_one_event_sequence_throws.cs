// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Monads;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintIndexes.when_rebuilding_stale_indexes;

/// <summary>
/// Admission only remembers and retries what it was asked for, and a registration asks only once. A sequence that is
/// never requested because an earlier one threw keeps a stale index.
/// </summary>
public class and_starting_the_reindex_of_one_event_sequence_throws : given.an_event_store_with_a_log_and_an_outbox
{
    TimeoutException _failure;

    void Establish()
    {
        _failure = new TimeoutException();
        var admission = Substitute.For<IConstraintReindexAdmission>();
        admission.Request(Arg.Any<ReindexConstraintsRequest>()).Returns(Task.FromException<Result<JobId, string>>(_failure));
        string key = new EventSequenceKey(EventSequenceId.Log, _eventStore, _namespace);
        _grainFactory.GetGrain<IConstraintReindexAdmission>(key, Arg.Any<string?>()).Returns(admission);
    }

    async Task Because() => await _constraintIndexes.RebuildStaleIndexes(_eventStore, [], [UniqueEmail()]);

    [Fact] void should_still_reindex_the_other_event_sequence() => _startedReindexes.Exists(request => request.EventSequenceId == EventSequenceId.Outbox).ShouldBeTrue();
    [Fact] void should_log_the_event_sequence_that_failed() => _logger.Entries.Any(entry =>
        entry.Level == LogLevel.Error &&
        entry.Exception == _failure &&
        entry.State.Any(field => field.Key == "EventSequenceId" && Equals(field.Value, EventSequenceId.Log))).ShouldBeTrue();
}
