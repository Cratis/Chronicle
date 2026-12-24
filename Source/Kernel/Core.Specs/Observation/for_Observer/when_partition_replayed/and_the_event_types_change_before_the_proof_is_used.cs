// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

[PerFactSpecificationLifecycle]
public class and_the_event_types_change_before_the_proof_is_used : given.an_observer_and_a_partition_replay_job
{
    static readonly EventType _addedType = new("order-shipped", EventTypeGeneration.First);

    [Fact]
    public async Task should_clear_the_failure_when_they_are_unchanged()
    {
        await ReplayWhile(() => _definitionStorage.State = _definitionStorage.State with { EventTypes = [_eventType] });

        PartitionIsFailed.ShouldBeFalse();
        PartitionIsHeld.ShouldBeFalse();
    }

    [Fact]
    public async Task should_keep_the_failure_when_a_type_is_added()
    {
        await ReplayWhile(() => _definitionStorage.State = _definitionStorage.State with { EventTypes = [_eventType, _addedType] });

        PartitionIsFailed.ShouldBeTrue();
        PartitionIsHeld.ShouldBeFalse();
    }

    [Fact]
    public async Task should_keep_the_failure_when_the_observer_starts_to_read_all_events()
    {
        // Every registered type was read, so only the replay's narrower scope can keep the failure.
        GivenRegisteredTypes(_eventType);
        await ReplayWhile(() => _stateStorage.State = _stateStorage.State with { SubscribesToAllEvents = true });

        PartitionIsFailed.ShouldBeTrue();
        PartitionIsHeld.ShouldBeFalse();
    }

    async Task ReplayWhile(Action change)
    {
        var changed = false;
        WhenProofIsStored = () =>
        {
            change();
            changed = true;
            return Task.CompletedTask;
        };
        await CompleteStep(await StartReplay(wildcard: false));
        changed.ShouldBeTrue();
    }
}
