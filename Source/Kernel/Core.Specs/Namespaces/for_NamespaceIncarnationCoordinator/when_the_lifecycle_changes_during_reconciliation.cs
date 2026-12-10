// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_the_lifecycle_changes_during_reconciliation : given.a_recovery_operation
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_not_commit_evidence_for_the_retired_operation(bool incarnationChanged)
    {
        SeedOutstandingAttempt(NamespaceRemovalStage.DeleteListing);
        var winner = incarnationChanged
            ? _original with { Incarnation = NamespaceIncarnationId.New() }
            : _original with { OperationId = Guid.NewGuid(), Revision = _original.Revision + 1 };
        _effects.OutcomeReached(_original).Returns(_ =>
        {
            _state = winner;
            return true;
        });

        var error = await Catch.Exception(() => _coordinator.Reconcile(_original.OperationId, _original.Revision));

        error.ShouldBeOfExactType<NamespaceLifecycleChanged>();
        _state.ShouldEqual(winner);
        await _effects.DidNotReceive().ReleaseReconciledListing(Arg.Any<NamespaceLifecycle>());
    }
}
