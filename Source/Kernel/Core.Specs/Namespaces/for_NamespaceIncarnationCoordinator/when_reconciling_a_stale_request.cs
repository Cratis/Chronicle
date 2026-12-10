// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_reconciling_a_stale_request : given.a_recovery_operation
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_refuse_before_reading_evidence(bool wrongOperation)
    {
        SeedOutstandingAttempt(NamespaceRemovalStage.Drop);
        var operation = wrongOperation ? Guid.NewGuid() : _original.OperationId;
        var revision = wrongOperation ? _original.Revision : _original.Revision - 1;

        var error = await Catch.Exception(() => _coordinator.Reconcile(operation, revision));

        error.ShouldBeOfExactType<NamespaceLifecycleChanged>();
        await _effects.DidNotReceive().OutcomeReached(Arg.Any<NamespaceLifecycle>());
        _writes.ShouldBeEmpty();
    }
}
