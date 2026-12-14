// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemovalRecovery;

public class when_observer_cleanup_stops_progressing : given.a_removal
{
    readonly TaskCompletionSource<NamespaceRemovalStageOutcome> _cleanup = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _stillRunning;

    void Establish() => _recovery = new(
        _storage,
        state => state.Stage == NamespaceRemovalStage.Cleanup ? _cleanup.Task : Task.FromResult(NamespaceRemovalStageOutcome.Completed),
        _clock,
        new NamespaceRemovalInFlight(),
        eventStore: _store,
        abandonedEffects: _abandonedEffects);

    async Task Because()
    {
        await _recovery.Tick(_name);
        await _recovery.Tick(_name);
        _clock.Advance(TimeSpan.FromSeconds(31));
        await _recovery.Tick(_name);
        _stillRunning = _abandonedEffects.IsRunning((_store, _name, _state.OperationId, NamespaceRemovalStage.Cleanup));
    }

    void Destroy() => _cleanup.TrySetResult(NamespaceRemovalStageOutcome.Completed);

    [Fact] void should_require_recovery_with_an_unknown_outcome() => (_state.Status, _state.LastFailure)
        .ShouldEqual((NamespaceLifecycleStatus.RecoveryRequired, "NamespaceRemovalOutcomeUnknown"));
    [Fact] void should_keep_the_cleanup_outstanding() => (_state.Stage, _state.AttemptInProgress, _state.DestructiveAttemptOutstanding)
        .ShouldEqual((NamespaceRemovalStage.Cleanup, true, true));
    [Fact] void should_track_the_cleanup_as_still_running() => _stillRunning.ShouldBeTrue();
}
