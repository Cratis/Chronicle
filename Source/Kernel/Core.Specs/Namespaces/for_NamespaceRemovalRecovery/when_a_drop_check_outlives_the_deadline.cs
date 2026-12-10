// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemovalRecovery;

public class when_a_drop_check_outlives_the_deadline : given.a_removal
{
    readonly TaskCompletionSource _check = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);

    bool _trackedAtTimeout;

    void Establish() => _execute = state =>
    {
        if (state.Stage != NamespaceRemovalStage.VerifyDropped) return Task.CompletedTask;
        _entered.TrySetResult();
        return _check.Task;
    };

    async Task Because()
    {
        var running = _recovery.Tick(_name);
        await _entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        await _clock.WaitForPendingTimer();
        await _recovery.Tick(_name);
        _clock.Advance(TimeSpan.FromSeconds(30));
        await running.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        _trackedAtTimeout = _abandonedEffects.IsRunning((_store, _name, _state.OperationId, NamespaceRemovalStage.VerifyDropped));
        await CreateRecovery().Tick(_name);
        _check.SetResult();
        await CreateRecovery().Tick(_name);
    }

    [Fact] void should_not_track_the_reissuable_check() => _trackedAtTimeout.ShouldBeFalse();
    [Fact] void should_fail_the_attempt_for_a_later_retry() => _state.AttemptInProgress.ShouldBeFalse();
    [Fact] void should_keep_the_removal_going() => _state.Status.ShouldEqual(NamespaceLifecycleStatus.Closing);
    [Fact] void should_not_overlap_the_check_before_the_retry_delay() => _effects.Count(_ => _ == NamespaceRemovalStage.VerifyDropped).ShouldEqual(1);
}
