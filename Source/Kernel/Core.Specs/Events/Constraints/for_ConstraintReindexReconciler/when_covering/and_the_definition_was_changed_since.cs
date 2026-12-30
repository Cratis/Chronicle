// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciler.when_covering;

/// <summary>
/// A rebuild requested for an earlier definition does not settle what is owed for the stored one.
/// </summary>
public class and_the_definition_was_changed_since : given.an_event_store_that_can_owe_rebuilds
{
    async Task Establish()
    {
        _namespaces.GetAll().Returns(Task.FromException<IEnumerable<EventStoreNamespaceName>>(new InvalidOperationException()));
        await _constraints.Register([Unique("UniqueEmail", "UserRegistered")]);
        _namespaces.GetAll().Returns([First]);
        await _constraintIndexes.Reindex(EventStore, First, EventSequenceId.Log, [Change(Unique("UniqueEmail", "UserInvited"))]);
        EndJobs();
    }

    async Task Because() => await _reconciler.Reconcile();

    [Fact] void should_not_count_the_earlier_rebuild() => _started.Count.ShouldEqual(2);
    [Fact] void should_rebuild_for_the_stored_definition() => _started[^1].Request.Changes.Single().Revision.ShouldEqual(Change(Unique("UniqueEmail", "UserRegistered")).Revision);
}
