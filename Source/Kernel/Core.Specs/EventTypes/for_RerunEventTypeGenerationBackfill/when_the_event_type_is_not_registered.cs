// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences.Migrations;

namespace Cratis.Chronicle.EventTypes.for_RerunEventTypeGenerationBackfill;

public class when_the_event_type_is_not_registered : given.a_rerun_command
{
    void Establish() => _eventStore.EventTypes.HasFor(Arg.Any<EventTypeId>(), Arg.Any<EventTypeGeneration?>()).Returns(false);

    async Task Because() => _result = await _scenario.Validate(new("store", "ns", _typeId));

    [Fact] void should_have_validation_errors() => _result.ShouldHaveValidationErrors();
    [Fact] async Task should_not_start_a_job() => await _jobs.DidNotReceiveWithAnyArgs().Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(default!);
}
