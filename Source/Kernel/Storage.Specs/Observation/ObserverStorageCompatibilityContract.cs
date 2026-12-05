// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>
/// Provider-independent downgrade checks over persisted event-store and namespace observer state.
/// </summary>
// Each fact persists a different observer initialization state and needs fresh provider storage.
[PerFactSpecificationLifecycle]
public abstract class ObserverStorageCompatibilityContract : Specification
{
    /// <summary>
    /// Opens storage over the same event store, without cached initialization state on persistent providers.
    /// </summary>
    /// <returns>The event-store storage.</returns>
    protected abstract IEventStoreStorage OpenStore();

    /// <summary>
    /// Opens namespace observer storage over the same database.
    /// </summary>
    /// <returns>The observer state storage.</returns>
    protected abstract IObserverStateStorage OpenObservers();

    static readonly DateTimeOffset _changedAt = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    [Fact] public async Task should_stamp_and_round_trip_the_owner()
    {
        (await OpenObservers().Save(new() { Identifier = "observer", LastHandledEventSequenceNumber = 42 }, EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        (await OpenObservers().Get("observer")).Owner.ShouldEqual(EventSequenceId.Log);
        (await OpenObservers().Get("observer")).LastHandledEventSequenceNumber.ShouldEqual((Concepts.Events.EventSequenceNumber)42);
    }
    [Fact] public async Task should_accept_the_same_owner()
    {
        (await OpenObservers().Save(new() { Identifier = "observer" }, EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        (await OpenObservers().Save(new() { Identifier = "observer", LastHandledEventSequenceNumber = 43 }, EventSequenceId.Log, (await OpenObservers().GetVersioned("observer")).Revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        (await OpenObservers().Get("observer")).LastHandledEventSequenceNumber.ShouldEqual((Concepts.Events.EventSequenceNumber)43);
    }
    [Fact] public async Task should_refuse_another_owner_without_changing_progress()
    {
        (await OpenObservers().Save(new() { Identifier = "observer", LastHandledEventSequenceNumber = 42 }, EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        (await OpenObservers().Save(new() { Identifier = "observer", LastHandledEventSequenceNumber = 99 }, "another-sequence", (await OpenObservers().GetVersioned("observer")).Revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.OwnedByAnotherSequence);
        var stored = await OpenObservers().Get("observer");
        stored.Owner.ShouldEqual(EventSequenceId.Log);
        stored.LastHandledEventSequenceNumber.ShouldEqual((Concepts.Events.EventSequenceNumber)42);
    }
    [Fact] public async Task should_only_change_the_owner_when_claiming()
    {
        (await OpenObservers().Save(new() { Identifier = "observer", LastHandledEventSequenceNumber = 42 }, EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        await OpenObservers().ClaimOwnership("observer", "another-sequence");
        var stored = await OpenObservers().Get("observer");
        stored.Owner.ShouldEqual((EventSequenceId)"another-sequence");
        stored.LastHandledEventSequenceNumber.ShouldEqual((Concepts.Events.EventSequenceNumber)42);
        (await OpenObservers().Save(stored with { LastHandledEventSequenceNumber = 99 }, EventSequenceId.Log, (await OpenObservers().GetVersioned(stored.Identifier)).Revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.OwnedByAnotherSequence);
        (await OpenObservers().Save(stored with { LastHandledEventSequenceNumber = 43 }, "another-sequence", (await OpenObservers().GetVersioned(stored.Identifier)).Revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
    }
    [Fact] public async Task should_not_create_state_when_claiming_a_missing_observer()
    {
        await OpenObservers().ClaimOwnership("observer", "another-sequence");
        (await OpenObservers().GetAll()).ShouldBeEmpty();
    }
    [Fact] public async Task should_round_trip_a_running_state_timestamp()
    {
        (await OpenObservers().Save(new() { Identifier = "observer" }, EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        (await OpenObservers().SaveRunningStateChangedAt("observer", _changedAt, EventSequenceId.Log)).ShouldBeTrue();
        (await OpenObservers().GetRunningStateChangedAt("observer")).ShouldEqual(_changedAt);
        (await OpenObservers().GetRunningStatesChangedAt())["observer"].ShouldEqual(_changedAt);
    }
    [Fact] public async Task should_keep_the_running_state_timestamp_when_saving_progress()
    {
        (await OpenObservers().Save(new() { Identifier = "observer" }, EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        await OpenObservers().SaveRunningStateChangedAt("observer", _changedAt, EventSequenceId.Log);
        (await OpenObservers().Save(new() { Identifier = "observer", LastHandledEventSequenceNumber = 43 }, EventSequenceId.Log, (await OpenObservers().GetVersioned("observer")).Revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        (await OpenObservers().GetRunningStateChangedAt("observer")).ShouldEqual(_changedAt);
        (await OpenObservers().Get("observer")).LastHandledEventSequenceNumber.ShouldEqual((Concepts.Events.EventSequenceNumber)43);
    }
    [Fact] public async Task should_keep_the_running_state_timestamp_when_claiming_ownership()
    {
        (await OpenObservers().Save(new() { Identifier = "observer" }, EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        await OpenObservers().SaveRunningStateChangedAt("observer", _changedAt, EventSequenceId.Log);
        await OpenObservers().ClaimOwnership("observer", "another-sequence");
        (await OpenObservers().GetRunningStateChangedAt("observer")).ShouldEqual(_changedAt);
    }
    [Fact] public async Task should_refuse_a_running_state_timestamp_from_another_owner()
    {
        (await OpenObservers().Save(new() { Identifier = "observer" }, EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        await OpenObservers().SaveRunningStateChangedAt("observer", _changedAt, EventSequenceId.Log);
        (await OpenObservers().SaveRunningStateChangedAt("observer", _changedAt.AddHours(1), "another-sequence")).ShouldBeFalse();
        (await OpenObservers().GetRunningStateChangedAt("observer")).ShouldEqual(_changedAt);
    }
    [Fact] public async Task should_read_an_unknown_running_state_timestamp_as_null()
    {
        (await OpenObservers().Save(new() { Identifier = "observer" }, EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        (await OpenObservers().GetRunningStateChangedAt("observer")).ShouldBeNull();
        (await OpenObservers().GetRunningStatesChangedAt()).ContainsKey("observer").ShouldBeFalse();
    }
    [Fact] public async Task should_clear_the_running_state_timestamp_when_writing_null()
    {
        (await OpenObservers().Save(new() { Identifier = "observer" }, EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        await OpenObservers().SaveRunningStateChangedAt("observer", _changedAt, EventSequenceId.Log);
        (await OpenObservers().SaveRunningStateChangedAt("observer", null, EventSequenceId.Log)).ShouldBeTrue();
        (await OpenObservers().GetRunningStateChangedAt("observer")).ShouldBeNull();
        (await OpenObservers().GetRunningStatesChangedAt()).ContainsKey("observer").ShouldBeFalse();
    }
    [Fact] public async Task should_move_the_running_state_timestamp_when_renaming()
    {
        (await OpenObservers().Save(new() { Identifier = "observer" }, EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        await OpenObservers().SaveRunningStateChangedAt("observer", _changedAt, EventSequenceId.Log);
        await OpenObservers().Rename("observer", "renamed");
        (await OpenObservers().GetRunningStateChangedAt("renamed")).ShouldEqual(_changedAt);
        (await OpenObservers().GetRunningStateChangedAt("observer")).ShouldBeNull();
    }
    [Fact] public async Task should_remove_the_running_state_timestamp_when_deleting()
    {
        (await OpenObservers().Save(new() { Identifier = "observer" }, EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        await OpenObservers().SaveRunningStateChangedAt("observer", _changedAt, EventSequenceId.Log);
        await OpenObservers().Delete("observer");
        (await OpenObservers().GetRunningStateChangedAt("observer")).ShouldBeNull();
        (await OpenObservers().GetRunningStatesChangedAt()).ShouldBeEmpty();
    }
    [Fact] public async Task should_not_create_state_when_saving_a_timestamp_for_a_missing_observer()
    {
        (await OpenObservers().SaveRunningStateChangedAt("observer", _changedAt, EventSequenceId.Log)).ShouldBeFalse();
        (await OpenObservers().GetAll()).ShouldBeEmpty();
        (await OpenObservers().GetRunningStateChangedAt("observer")).ShouldBeNull();
    }
    [Fact] public async Task should_allow_a_missing_legacy_observer() => (await Check()).ShouldBeNull();
    [Fact] public async Task should_not_treat_shadow_claims_as_a_downgrade_floor()
    {
        (await OpenObservers().Save(
            new()
            {
                Identifier = "observer",
                PartitionClaims = [new("partition", ClaimHolderKind.PartitionCatchUp, null, new(3), 42, [])],
                ObserverWideClaim = new(ClaimHolderKind.ObserverCatchUp, null, new(7), 50, []),
                OwnershipRevision = new(7)
            },
            EventSequenceId.Log,
            ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        (await Check()).ShouldBeNull();
        var stored = await OpenObservers().Get("observer");
        stored.PartitionClaims.Single().Epoch.ShouldEqual(new ClaimEpoch(3));
        stored.ObserverWideClaim.Epoch.ShouldEqual(new ClaimEpoch(7));
        stored.OwnershipRevision.ShouldEqual(new OwnershipRevision(7));
    }
    [Fact] public async Task should_preserve_shadow_claims_when_claiming_the_sequence_owner()
    {
        (await OpenObservers().Save(
            new()
            {
                Identifier = "observer",
                PartitionClaims = [new("partition", ClaimHolderKind.PartitionCatchUp, null, new(3), 42, [])],
                ObserverWideClaim = new(ClaimHolderKind.ObserverCatchUp, null, new(7), 50, []),
                OwnershipRevision = new(7)
            },
            EventSequenceId.Log,
            ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        await OpenObservers().ClaimOwnership("observer", "another-sequence");
        var stored = await OpenObservers().Get("observer");
        stored.PartitionClaims.Single().Epoch.ShouldEqual(new ClaimEpoch(3));
        stored.ObserverWideClaim.Epoch.ShouldEqual(new ClaimEpoch(7));
        stored.OwnershipRevision.ShouldEqual(new OwnershipRevision(7));
    }
    [Fact] public async Task should_allow_store_setup_before_observer_enablement()
    {
        await OpenStore().MarkInitialized();
        (await Check()).ShouldBeNull();
    }
    [Fact] public async Task should_allow_a_refused_initialization_attempt()
    {
        (await OpenObservers().Save(new() { Identifier = "observer", Initialization = new(ObserverInitializationState.NotInitialized, ["unfinished job"]) }, EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        (await Check()).ShouldBeNull();
    }
    [Fact] public async Task should_allow_an_observer_awaiting_registration()
    {
        (await OpenObservers().Save(new() { Identifier = "observer", Initialization = new(ObserverInitializationState.AwaitingRegistration, []) }, EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        (await Check()).ShouldBeNull();
    }
    [Fact] public async Task should_refuse_an_initialized_store_without_a_control_record()
    {
        await OpenStore().MarkObserversInitialized();
        (await Check()).ShouldBeOfExactType<ObserverKernelBelowDowngradeFloor>();
    }
    [Fact] public async Task should_refuse_an_initialized_control_in_an_uninitialized_store()
    {
        await SaveControl();
        (await Check()).ShouldBeOfExactType<ObserverKernelBelowDowngradeFloor>();
    }
    [Fact] public async Task should_refuse_an_initializing_observer_without_a_control_record()
    {
        await SaveInitialization(ObserverInitializationState.Initializing);
        (await Check()).ShouldBeOfExactType<ObserverKernelBelowDowngradeFloor>();
    }
    [Fact] public async Task should_refuse_an_initialized_observer_without_a_control_record()
    {
        await SaveInitialization(ObserverInitializationState.Initialized);
        (await Check()).ShouldBeOfExactType<ObserverKernelBelowDowngradeFloor>();
    }
    [Fact] public async Task should_allow_the_gate_kernel_to_read_an_initializing_observer()
    {
        await SaveInitialization(ObserverInitializationState.Initializing);
        (await Check(true)).ShouldBeNull();
    }
    [Fact] public async Task should_allow_the_gate_kernel_to_read_an_initialized_observer()
    {
        await SaveInitialization(ObserverInitializationState.Initialized);
        (await Check(true)).ShouldBeNull();
    }
    [Fact] public async Task should_allow_the_gate_kernel_to_read_an_initialized_store()
    {
        await OpenStore().MarkObserversInitialized();
        (await Check(true)).ShouldBeNull();
    }
    [Fact] public async Task should_allow_the_gate_kernel_to_read_an_initialized_control()
    {
        await SaveControl();
        (await Check(true)).ShouldBeNull();
    }
    [Fact] public async Task should_not_write_markers_or_control_while_checking_legacy_state()
    {
        await Check();
        (await OpenStore().AreObserversInitialized()).ShouldBeFalse();
        (await OpenObservers().Get("observer")).TypeSetControl.ShouldBeNull();
    }
    [Fact] public async Task should_keep_initialized_state_after_a_refusal()
    {
        await SaveControl();
        await OpenStore().MarkObserversInitialized();
        await Check();
        (await OpenStore().AreObserversInitialized()).ShouldBeTrue();
        (await OpenObservers().Get("observer")).TypeSetControl!.Revision.Value.ShouldEqual(1L);
    }

    async Task SaveInitialization(ObserverInitializationState state) => (await OpenObservers().Save(
        new()
        {
            Identifier = "observer",
            Initialization = new(state, [])
        },
        EventSequenceId.Log,
        (await OpenObservers().GetVersioned("observer")).Revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);

    async Task SaveControl() => (await OpenObservers().Save(
        new()
        {
            Identifier = "observer",
            TypeSetControl = new(new(1), new("reactor", ObserverFilters.None), new Dictionary<Concepts.Events.EventTypeId, ObserverTypeSetMember>(), [])
        },
        EventSequenceId.Log,
        (await OpenObservers().GetVersioned("observer")).Revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);

    async Task<Exception?> Check(bool supportsInitializedObservers = false)
    {
        var state = await OpenObservers().Get("observer");
        return await Catch.Exception(() => OpenStore().EnsureObserverCompatibility(state, supportsInitializedObservers));
    }
}
