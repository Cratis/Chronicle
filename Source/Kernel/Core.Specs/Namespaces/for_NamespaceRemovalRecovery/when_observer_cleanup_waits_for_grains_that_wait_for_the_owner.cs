// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemovalRecovery;

/// <summary>
/// Cleanup unsubscribes observers that may be waiting for the owner, for admission of the same namespace. The owner's
/// turn must end while Cleanup runs, or neither finishes until the attempt's deadline.
/// </summary>
public class when_observer_cleanup_waits_for_grains_that_wait_for_the_owner : given.a_removal
{
    readonly TaskCompletionSource _cleanup = new(TaskCreationOptions.RunContinuationsAsynchronously);
    NamespaceRemovalInFlight _inFlight;
    NamespaceLifecycle _whileCleaning;

    void Establish()
    {
        _execute = state => state.Stage == NamespaceRemovalStage.Cleanup ? _cleanup.Task : Task.CompletedTask;
        _inFlight = new();
        _recovery = new(
            _storage,
            async state =>
            {
                _effects.Add(state.Stage);
                await _execute(state);
                return NamespaceRemovalStageOutcome.Completed;
            },
            _clock,
            _inFlight);
    }

    async Task Because()
    {
        await _recovery.Tick(_name);
        await _recovery.Tick(_name);
        _whileCleaning = _state;
        _inFlight.TryGet(_state, out var held);
        _cleanup.SetResult();
        await held!;
        await _recovery.Tick(_name);
    }

    [Fact] void should_end_the_turn_with_cleanup_still_outstanding() => _whileCleaning.DestructiveAttemptOutstanding.ShouldBeTrue();
    [Fact] void should_keep_the_attempt_open_while_cleanup_runs() => _whileCleaning.Status.ShouldEqual(NamespaceLifecycleStatus.Closing);
    [Fact] void should_issue_cleanup_once() => _effects.Count(_ => _ == NamespaceRemovalStage.Cleanup).ShouldEqual(1);
    [Fact] void should_complete_the_removal_once_cleanup_ends() => _state.Status.ShouldEqual(NamespaceLifecycleStatus.Removed);
}
