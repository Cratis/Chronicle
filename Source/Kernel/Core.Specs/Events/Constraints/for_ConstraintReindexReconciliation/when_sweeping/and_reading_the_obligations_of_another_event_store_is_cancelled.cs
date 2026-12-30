// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Events.Constraints;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciliation.when_sweeping;

public class and_reading_the_obligations_of_another_event_store_is_cancelled : given.two_event_stores
{
    async Task Establish()
    {
        await SecondStoreOwesARebuild();
        var cancelled = Substitute.For<IConstraintReindexObligationStorage>();
        cancelled.GetAll().Returns(Task.FromException<IReadOnlyCollection<ConstraintReindexObligation>>(new OperationCanceledException()));
        _firstStorage.ConstraintReindexObligations.Returns(cancelled);
    }

    async Task Because() => await _reconciliation.Sweep();

    [Fact] async Task should_reconcile_the_event_store_that_owes_a_rebuild() => await _reconciler.Received(1).Reconcile();
}
