// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_reconciling_a_cleanup_left_outstanding_by_an_earlier_kernel : given.a_recovery_operation
{
    NamespaceLifecycle _reconciled;

    void Establish()
    {
        SeedOutstandingAttempt(NamespaceRemovalStage.Cleanup);
        _state = _original = _original with { LastFailure = "NamespaceRemovalOutcomeUnknown" };
        _effects.OutcomeReached(_original).Returns(true);
    }

    async Task Because()
    {
        _reconciled = await _coordinator.Reconcile(_original.OperationId, _original.Revision);
        _result = await _coordinator.Resume(_reconciled.OperationId, _reconciled.Revision);
    }

    [Fact] void should_advance_to_settle_reactions() => (_reconciled.Status, _reconciled.Stage)
        .ShouldEqual((NamespaceLifecycleStatus.RecoveryRequired, NamespaceRemovalStage.SettleReactions));
    [Fact] void should_clear_the_outstanding_attempt() => (_reconciled.AttemptInProgress, _reconciled.DestructiveAttemptOutstanding)
        .ShouldEqual((false, false));
    [Fact] void should_resume_closing_at_settle_reactions() => (_result.Status, _result.Stage)
        .ShouldEqual((NamespaceLifecycleStatus.Closing, NamespaceRemovalStage.SettleReactions));
    [Fact] async Task should_not_repeat_cleanup() => await _effects.DidNotReceive().Remove(Arg.Any<NamespaceLifecycle>());
}
