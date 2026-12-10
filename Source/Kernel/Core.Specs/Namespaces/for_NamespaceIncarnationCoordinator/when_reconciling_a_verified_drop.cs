// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_reconciling_a_verified_drop : given.a_recovery_operation
{
    void Establish()
    {
        SeedOutstandingAttempt(NamespaceRemovalStage.Drop);
        _effects.OutcomeReached(_original).Returns(true);
        var abandoned = new NamespaceRemovalAbandonedEffects(NullLogger<NamespaceRemovalAbandonedEffects>.Instance);
        var drop = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        abandoned.Track(("store", _name, _original.OperationId, _original.Stage), drop.Task);
        drop.SetResult();
        _coordinator = new(_name, _lifecycle, _marker, _effects, _clock, eventStore: "store", abandonedEffects: abandoned);
    }

    async Task Because() => _result = await _coordinator.Reconcile(_original.OperationId, _original.Revision);

    [Fact] void should_advance_only_one_revision() => _writes.Single().Revision.ShouldEqual(_original.Revision + 1);
    [Fact] void should_leave_the_name_closed_for_resume() => _result.Status.ShouldEqual(NamespaceLifecycleStatus.RecoveryRequired);
    [Fact] void should_advance_to_drop_verification() => _result.Stage.ShouldEqual(NamespaceRemovalStage.VerifyDropped);
    [Fact] void should_clear_the_attempt() => _result.AttemptInProgress.ShouldBeFalse();
    [Fact] void should_clear_the_destructive_intent() => _result.DestructiveAttemptOutstanding.ShouldBeFalse();
    [Fact] async Task should_release_cached_namespace_storage() => await _effects.Received(1).ReleaseReconciledDrop(_result);
    [Fact] async Task should_not_repeat_any_effect() => await _effects.DidNotReceive().Remove(Arg.Any<NamespaceLifecycle>());
}
