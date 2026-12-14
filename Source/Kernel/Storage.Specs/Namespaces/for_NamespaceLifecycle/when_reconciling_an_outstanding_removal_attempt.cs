// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Storage.Namespaces.for_NamespaceLifecycle;

public class when_reconciling_an_outstanding_removal_attempt : Specification
{
    static readonly DateTimeOffset _now = DateTimeOffset.UnixEpoch;

    [Theory]
    [InlineData(NamespaceRemovalStage.Cleanup, NamespaceRemovalStage.SettleReactions, NamespaceLifecycleStatus.RecoveryRequired)]
    [InlineData(NamespaceRemovalStage.Drop, NamespaceRemovalStage.VerifyDropped, NamespaceLifecycleStatus.RecoveryRequired)]
    [InlineData(NamespaceRemovalStage.DeleteListing, NamespaceRemovalStage.Complete, NamespaceLifecycleStatus.Removed)]
    public void should_preserve_removal_history_at_the_next_checkpoint(
        NamespaceRemovalStage stage,
        NamespaceRemovalStage next,
        NamespaceLifecycleStatus status)
    {
        var before = (SeedRemoval() with { Stage = stage }).BeginAttempt(_now).RequireRecovery("UnknownOutcome");

        var after = before.ReconcileStage(_now);

        (after.Stage, after.Status).ShouldEqual((next, status));
        after.OperationId.ShouldEqual(before.OperationId);
        after.Incarnation.ShouldEqual(before.Incarnation);
        after.TotalAttempts.ShouldEqual(before.TotalAttempts);
        after.StageAttempts.ShouldEqual(0);
        after.Deadline.ShouldBeNull();
        after.DestructiveActionIssued.ShouldBeTrue();
    }

    [Fact]
    void should_not_advance_without_an_outstanding_destructive_attempt()
    {
        var before = (SeedRemoval() with { Stage = NamespaceRemovalStage.Drop }).RequireRecovery("BudgetExhausted");

        Catch.Exception(() => before.ReconcileStage(_now)).ShouldBeOfExactType<InvalidOperationException>();
    }

    static NamespaceLifecycle SeedRemoval() => NamespaceLifecycle.Open("orders", NamespaceIncarnationId.New(), _now).BeginRemoval(Guid.NewGuid(), _now);
}
