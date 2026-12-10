// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_resuming_after_reconciling_a_drop : given.a_recovery_operation
{
    void Establish()
    {
        SeedOutstandingAttempt(NamespaceRemovalStage.Drop);
        _effects.OutcomeReached(_original).Returns(true);
    }

    async Task Because()
    {
        var reconciled = await _coordinator.Reconcile(_original.OperationId, _original.Revision);
        _result = await _coordinator.Resume(reconciled.OperationId, reconciled.Revision);
    }

    [Fact] void should_grant_a_new_budget_at_the_next_checkpoint() => (_result.Status, _result.Stage)
        .ShouldEqual((NamespaceLifecycleStatus.Closing, NamespaceRemovalStage.VerifyDropped));
    [Fact] async Task should_not_repeat_the_drop() => await _effects.DidNotReceive().Remove(Arg.Is<NamespaceLifecycle>(state => state.Stage == NamespaceRemovalStage.Drop));
}
