// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Testing.ReadModels.for_ReadModelScenario.when_projecting_with_children_from;

public class and_one_event_adds_the_same_key_to_two_collections : Specification
{
    ReadModelScenario<DepotApprovalBoard> _scenario;

    void Establish() => _scenario = new ReadModelScenario<DepotApprovalBoard>();

    async Task Because() =>
        await _scenario.Given
            .ForEventSource(new EventSourceId(Guid.NewGuid()))
            .Events(new ShiftLogged("Operations", "alice", 7m));

    [Fact] void should_add_the_child_to_the_first_collection() => _scenario.Instance!.Shifts.ShouldContainOnly(new ShiftEntry("alice", 7m));
    [Fact] void should_add_the_child_to_the_second_collection() => _scenario.Instance!.ToApprove.ShouldContainOnly(new ShiftEntry("alice", 7m));
}
