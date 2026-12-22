// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences.Migrations.for_MigrateExistingEventsForTypeStep.when_performing;

public class and_resuming_a_closed_scan : given.the_job_step
{
    readonly List<(bool ScanClosed, int Writes)> _stateAtDefinitionRead = [];

    void Establish()
    {
        _stateStorage.State.EventTypeId = _eventTypeId;
        _stateStorage.State.ScanClosed = true;
        var stats = _silo.StorageManager.GetStorageStats(nameof(MigrateExistingEventsForTypeStepState))!;
        stats.ResetCounts();
        var store = _storage.GetEventStore(_jobStepKey.Scope);
        var definition = new EventTypeDefinition(_eventTypeId, EventTypeOwner.Server, false, [new(1, new JsonSchema())], []);
        store.EventTypes.GetDefinition(_eventTypeId).Returns(_ =>
        {
            _stateAtDefinitionRead.Add((_stateStorage.State.ScanClosed, stats.Writes));
            return definition;
        });
        var @namespace = store.GetNamespace(_jobStepKey.Namespace);
        @namespace.GetEventSequences().Returns(Array.Empty<EventSequenceId>());
        @namespace.GetEventSequence(EventSequenceId.Log).GetFromSequenceNumber(
            EventSequenceNumber.First,
            eventTypes: Arg.Any<IEnumerable<EventType>>(),
            cancellationToken: Arg.Any<CancellationToken>()).Returns(Substitute.For<IEventCursor>());
    }

    async Task Because()
    {
        var result = await _jobStep.BeginTestRun().Perform(_stateStorage.State);
        result.RethrowError();
    }

    [Fact] void should_persist_reopening_before_scanning_and_closing_before_the_final_read() =>
        _stateAtDefinitionRead.ShouldEqual([(false, 1), (false, 1), (true, 2)]);
}
