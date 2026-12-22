// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.EventSequences.Migrations;

namespace Cratis.Chronicle.EventTypes.for_RerunEventTypeGenerationBackfill;

public class when_the_event_store_does_not_exist : given.a_rerun_command
{
    void Establish() => _storage.HasEventStore(Arg.Any<EventStoreName>()).Returns(false);

    async Task Because() => _result = await _scenario.Validate(new("typo-store", "ns", _typeId));

    [Fact] void should_have_validation_errors() => _result.ShouldHaveValidationErrors();
    [Fact] void should_not_open_the_store_because_that_can_create_it() => _storage.DidNotReceiveWithAnyArgs().GetEventStore(default!);
    [Fact] async Task should_not_start_a_job() => await _jobs.DidNotReceiveWithAnyArgs().Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(default!);
}
