// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_reconciling_a_cleanup_with_observers_remaining : given.a_recovery_operation
{
    NamespaceLifecycle[] _reconcileWrites;
    Exception? _abortError;
    bool _ranCleanupBeforeResume;

    void Establish()
    {
        SeedOutstandingAttempt(NamespaceRemovalStage.Cleanup);
        _effects.OutcomeReached(_original).Returns(false);
    }

    async Task Because()
    {
        _result = await _coordinator.Reconcile(_original.OperationId, _original.Revision);
        _reconcileWrites = [.. _writes];
        _ranCleanupBeforeResume = _order.Contains(nameof(NamespaceRemovalStage.Cleanup));
        _abortError = await Catch.Exception(() => _coordinator.Abort(_result.OperationId, _result.Revision));
        await _coordinator.Resume(_result.OperationId, _result.Revision);
        await _coordinator.Remove(_result.Incarnation);
    }

    [Fact] void should_stay_at_cleanup() => _result.Stage.ShouldEqual(NamespaceRemovalStage.Cleanup);
    [Fact] void should_stay_in_recovery() => _result.Status.ShouldEqual(NamespaceLifecycleStatus.RecoveryRequired);
    [Fact] void should_release_the_outstanding_attempt() => (_result.AttemptInProgress, _result.DestructiveAttemptOutstanding)
        .ShouldEqual((false, false));
    [Fact] void should_record_that_observers_remain() => _result.LastFailure.ShouldEqual("NamespaceObserversRemain");
    [Fact] void should_keep_abort_refused() => _abortError.ShouldBeOfExactType<NamespaceRemovalCannotBeAborted>();
    [Fact] void should_not_repeat_cleanup_during_reconciliation() => _ranCleanupBeforeResume.ShouldBeFalse();
    [Fact] void should_write_one_revision_for_reconciliation() => _reconcileWrites.Single().Revision.ShouldEqual(_original.Revision + 1);
    [Fact] async Task should_reissue_cleanup_after_resume() => await _effects.Received(1)
        .Remove(Arg.Is<NamespaceLifecycle>(state => state.Stage == NamespaceRemovalStage.Cleanup));
}
