// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemovalRecovery;

public class when_observer_cleanup_progresses_past_the_attempt_deadline : given.a_removal
{
    readonly TaskCompletionSource<NamespaceRemovalStageOutcome> _cleanup = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly NamespaceRemovalInFlight _inFlight = new();
    readonly List<NamespaceLifecycleStatus> _statuses = [];

    void Establish() => _recovery = new(
        _storage,
        state =>
        {
            _effects.Add(state.Stage);
            return state.Stage == NamespaceRemovalStage.Cleanup ? _cleanup.Task : Task.FromResult(NamespaceRemovalStageOutcome.Completed);
        },
        _clock,
        _inFlight);

    async Task Because()
    {
        await Tick();
        await Tick();
        _inFlight.TryGet(_state, out var held);
        _inFlight.Progressed();
        _clock.Advance(TimeSpan.FromSeconds(31));
        await Tick();
        _inFlight.Progressed();
        _clock.Advance(TimeSpan.FromSeconds(61));
        await Tick();
        _cleanup.SetResult(NamespaceRemovalStageOutcome.Completed);
        await held!;
        await Tick();
    }

    async Task Tick()
    {
        await _recovery.Tick(_name);
        _statuses.Add(_state.Status);
    }

    [Fact] void should_never_require_recovery() => _statuses.Contains(NamespaceLifecycleStatus.RecoveryRequired).ShouldBeFalse();
    [Fact] void should_issue_cleanup_once() => _effects.Count(_ => _ == NamespaceRemovalStage.Cleanup).ShouldEqual(1);
    [Fact] void should_complete_the_removal() => _state.Status.ShouldEqual(NamespaceLifecycleStatus.Removed);
}
