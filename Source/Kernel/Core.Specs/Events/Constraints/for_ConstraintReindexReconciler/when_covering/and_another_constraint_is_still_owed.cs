// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciler.when_covering;

/// <summary>
/// An operator can rebuild one constraint of several.
/// </summary>
public class and_another_constraint_is_still_owed : given.an_event_store_that_can_owe_rebuilds
{
    async Task Establish()
    {
        _namespaces.GetAll().Returns(Task.FromException<IEnumerable<EventStoreNamespaceName>>(new InvalidOperationException()));
        await _constraints.Register([Unique("UniqueEmail", "UserRegistered"), Unique("UniquePhone", "UserRegistered")]);
        _namespaces.GetAll().Returns([First]);
        await _constraintIndexes.Reindex(EventStore, First, EventSequenceId.Log, [Change(Unique("UniqueEmail", "UserRegistered"))]);
        EndJobs();
    }

    async Task Because() => await _reconciler.Reconcile();

    [Fact] void should_rebuild_each_constraint_once() => StartedNames.ShouldContainOnly("UniqueEmail", "UniquePhone");
    [Fact] async Task should_owe_nothing() => (await Owed()).ShouldBeEmpty();
}
