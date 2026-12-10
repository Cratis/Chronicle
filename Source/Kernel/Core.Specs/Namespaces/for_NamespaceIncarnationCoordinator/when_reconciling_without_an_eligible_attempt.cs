// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_reconciling_without_an_eligible_attempt : given.a_recovery_operation
{
    [Theory]
    [InlineData(NamespaceLifecycleStatus.Closing, NamespaceRemovalStage.Drop, true)]
    [InlineData(NamespaceLifecycleStatus.RecoveryRequired, NamespaceRemovalStage.Drop, false)]
    [InlineData(NamespaceLifecycleStatus.RecoveryRequired, NamespaceRemovalStage.Forget, true)]
    public async Task should_refuse_before_reading_evidence(NamespaceLifecycleStatus status, NamespaceRemovalStage stage, bool outstanding)
    {
        SeedOutstandingAttempt(stage);
        _state = _original = _original with { Status = status, AttemptInProgress = outstanding, DestructiveAttemptOutstanding = outstanding };

        var error = await Catch.Exception(() => _coordinator.Reconcile(_original.OperationId, _original.Revision));

        NamespaceExceptionCodes.For(error).ShouldEqual("NamespaceRemovalNotReconcilable");
        await _effects.DidNotReceive().OutcomeReached(Arg.Any<NamespaceLifecycle>());
        _writes.ShouldBeEmpty();
    }
}
