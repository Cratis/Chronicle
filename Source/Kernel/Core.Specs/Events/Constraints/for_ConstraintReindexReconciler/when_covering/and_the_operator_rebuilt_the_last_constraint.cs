// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciler.when_covering;

/// <summary>
/// The rebuild an operator started must not be repeated once it has ended.
/// </summary>
public class and_the_operator_rebuilt_the_last_constraint : given.an_event_store_that_can_owe_rebuilds
{
    async Task Establish()
    {
        _namespaces.GetAll().Returns(Task.FromException<IEnumerable<EventStoreNamespaceName>>(new InvalidOperationException()));
        await _constraints.Register([Unique("UniqueEmail", "UserRegistered")]);
        _namespaces.GetAll().Returns([First]);
        await _constraintIndexes.Reindex(EventStore, First, EventSequenceId.Log, [Change(Unique("UniqueEmail", "UserRegistered"))]);
        EndJobs();
    }

    async Task Because() => await _reconciler.Reconcile();

    [Fact] void should_start_only_the_rebuild_of_the_operator() => _started.Count.ShouldEqual(1);
    [Fact] async Task should_owe_nothing() => (await Owed()).ShouldBeEmpty();
}
