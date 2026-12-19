// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Events.Constraints;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RebuildConstraintIndexesForUtcInstants.when_applying_up;

public class and_the_schema_cannot_be_read : given.a_rebuild_constraint_indexes_for_utc_instants_patch
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_reindex_when_the_event_type_may_have_date_time_values(bool lookupFails)
    {
        _constraintsStorage.GetDefinitions().Returns(Task.FromResult<IEnumerable<IConstraintDefinition>>(
            [new UniqueConstraintDefinition("unique-value", [new("recorded", ["value"])])]));
        _eventTypesStorage.GetAllGenerationsForEventType(Arg.Is<EventType>(_ => _.Id == "recorded")).Returns(_ => lookupFails
            ? Task.FromException<IEnumerable<EventTypeSchema>>(new InvalidOperationException())
            : Task.FromResult<IEnumerable<EventTypeSchema>>([]));

        await _patch.Up();

        await _jobsManager.Received(1).Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Is<ReindexConstraintsRequest>(_ =>
            _.EventSequenceId == EventSequenceId.Log && _.Changes.Any(change => change.Name == "unique-value")));
    }
}
