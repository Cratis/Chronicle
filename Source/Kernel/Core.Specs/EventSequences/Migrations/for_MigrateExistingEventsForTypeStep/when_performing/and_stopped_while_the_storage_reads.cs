// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences.Migrations.for_MigrateExistingEventsForTypeStep.when_performing;

public class and_stopped_while_the_storage_reads : given.the_job_step
{
    Action _stop;
    Catch<JobStepResult> _result;

    void Establish()
    {
        var store = _storage.GetEventStore(_jobStepKey.Scope);
        store.EventTypes.GetDefinition(_eventTypeId).Returns(new EventTypeDefinition(_eventTypeId, EventTypeOwner.Server, false, [new(1, new JsonSchema())], []));
        var @namespace = store.GetNamespace(_jobStepKey.Namespace);
        @namespace.GetEventSequences().Returns(Array.Empty<EventSequenceId>());

        // A database driver can link the caller's token to its own, so the exception carries another token.
        var cursor = Substitute.For<IEventCursor>();
        cursor.MoveNext().Returns<bool>(_ =>
        {
            _stop();
            throw new OperationCanceledException(new CancellationToken(true));
        });
        @namespace.GetEventSequence(EventSequenceId.Log).GetFromSequenceNumber(
            EventSequenceNumber.First,
            eventTypes: Arg.Any<IEnumerable<EventType>>(),
            cancellationToken: Arg.Any<CancellationToken>()).Returns(cursor);
    }

    async Task Because()
    {
        var run = _jobStep.BeginTestRun();
        _stop = () => run.Stop();
        _result = await run.Perform(new MigrateExistingEventsForTypeStepState { EventTypeId = _eventTypeId });
    }

    [Fact] void should_report_cancellation_without_a_partial_result() =>
        (_result.TryGetResult(out var result) && result.TryGetError(out var error) && error.Cancelled && !error.HasPartialResult).ShouldBeTrue();
}
