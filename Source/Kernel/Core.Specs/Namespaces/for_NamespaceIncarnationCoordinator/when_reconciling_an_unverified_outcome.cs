// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_reconciling_an_unverified_outcome : given.a_recovery_operation
{
    Exception _error;

    void Establish()
    {
        SeedOutstandingAttempt(NamespaceRemovalStage.Drop);
        _effects.OutcomeReached(_original).Returns(false);
    }

    async Task Because() => _error = await Catch.Exception(() => _coordinator.Reconcile(_original.OperationId, _original.Revision));

    [Fact] void should_refuse_with_the_stable_code() => NamespaceExceptionCodes.For(_error).ShouldEqual("NamespaceRemovalOutcomeUnverified");
    [Fact] void should_leave_the_lifecycle_unchanged() => _state.ShouldEqual(_original);
    [Fact] async Task should_not_release_cached_namespace_storage() => await _effects.DidNotReceive().ReleaseReconciledDrop(Arg.Any<NamespaceLifecycle>());
    [Fact] async Task should_not_repeat_the_effect() => await _effects.DidNotReceive().Remove(Arg.Any<NamespaceLifecycle>());
}
