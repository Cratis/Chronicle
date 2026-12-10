// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_reconciling_a_verified_listing_deletion : given.a_recovery_operation
{
    void Establish()
    {
        SeedOutstandingAttempt(NamespaceRemovalStage.DeleteListing);
        _effects.OutcomeReached(_original).Returns(true);
        _effects.ReleaseReconciledListing(Arg.Any<NamespaceLifecycle>()).Returns(_ =>
        {
            _order.Add("ReleaseListing");
            return Task.CompletedTask;
        });
    }

    async Task Because() => _result = await _coordinator.Reconcile(_original.OperationId, _original.Revision);

    [Fact] void should_acknowledge_removal() => _result.Status.ShouldEqual(NamespaceLifecycleStatus.Removed);
    [Fact] void should_release_cached_state_only_after_the_tombstone_is_written() => _order.ShouldEqual<string>(["WriteRemoved", "ReleaseListing"]);
    [Fact] async Task should_not_repeat_listing_deletion() => await _effects.DidNotReceive().Remove(Arg.Any<NamespaceLifecycle>());
}
