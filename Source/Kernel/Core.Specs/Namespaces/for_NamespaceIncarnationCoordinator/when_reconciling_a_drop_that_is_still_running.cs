// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_reconciling_a_drop_that_is_still_running : given.a_recovery_operation
{
    readonly TaskCompletionSource _drop = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Exception _error;

    void Establish()
    {
        SeedOutstandingAttempt(NamespaceRemovalStage.Drop);
        _effects.OutcomeReached(_original).Returns(true);
        var abandoned = new NamespaceRemovalAbandonedEffects(NullLogger<NamespaceRemovalAbandonedEffects>.Instance);
        abandoned.Track(("store", _name, _original.OperationId, _original.Stage), _drop.Task);
        _coordinator = new(_name, _lifecycle, _marker, _effects, _clock, eventStore: "store", abandonedEffects: abandoned);
    }

    async Task Because() => _error = await Catch.Exception(() => _coordinator.Reconcile(_original.OperationId, _original.Revision));

    void Destroy() => _drop.SetResult();

    [Fact] void should_refuse_reconciliation() => _error.ShouldBeOfExactType<NamespaceRemovalOutcomeUnverified>();
    [Fact] void should_not_write_a_new_lifecycle() => _writes.ShouldBeEmpty();
    [Fact] async Task should_not_inspect_the_outcome() => await _effects.DidNotReceive().OutcomeReached(Arg.Any<NamespaceLifecycle>());
}
