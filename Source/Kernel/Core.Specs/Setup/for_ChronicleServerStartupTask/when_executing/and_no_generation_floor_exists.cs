// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections.Generations.Enablement;

namespace Orleans.Hosting.for_ChronicleServerStartupTask.when_executing;

public class and_no_generation_floor_exists : given.a_startup_task
{
    void Establish() => _storage.ReadGenerationFloors(Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyDictionary<EventStoreName, GenerationFloor>>(new Dictionary<EventStoreName, GenerationFloor>()));

    Task Because() => Execute();

    [Fact] void should_read_generation_floors_before_applying_patches() => Received.InOrder(() =>
    {
        _storage.ReadGenerationFloors(Arg.Any<CancellationToken>());
        _patchRunner.ApplyPatches(Arg.Any<CancellationToken>());
    });

    [Fact] void should_still_apply_patches() => _patchRunner.Received(1).ApplyPatches(Arg.Any<CancellationToken>());
    [Fact] void should_not_write_the_event_store_floor_without_opt_in() => _eventStoreStorage.GenerationFloor.DidNotReceiveWithAnyArgs().Advance(Arg.Any<GenerationFloorAdvance>());
    [Fact] void should_not_write_the_system_store_floor_without_opt_in() => _systemStoreStorage.GenerationFloor.DidNotReceiveWithAnyArgs().Advance(Arg.Any<GenerationFloorAdvance>());
}
