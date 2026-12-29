// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Testing.ReadModels.for_ReadModelScenario.when_projecting_with_children_from;

public class and_one_event_adds_a_plain_value_and_a_child : Specification
{
    ReadModelScenario<DepotWorkerBoard> _scenario;

    void Establish() => _scenario = new ReadModelScenario<DepotWorkerBoard>();

    async Task Because() =>
        await _scenario.Given
            .ForEventSource(new EventSourceId(Guid.NewGuid()))
            .Events(new ShiftLogged("Operations", "alice", 7m));

    [Fact] void should_add_the_plain_value() => _scenario.Instance!.Workers.ShouldContainOnly("alice");
    [Fact] void should_add_the_child() => _scenario.Instance!.Shifts.ShouldContainOnly(new ShiftEntry("alice", 7m));
}
