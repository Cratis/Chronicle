// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Storage.Events.Constraints;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciler.when_reconciling;

/// <summary>
/// A job can end between two passes, so nothing but the reconciler knows that it was started.
/// </summary>
public class and_the_obligation_can_not_be_removed : given.an_event_store_that_can_owe_rebuilds
{
    readonly UniqueConstraintDefinition _first = Unique("UniqueEmail", "UserRegistered");
    readonly UniqueConstraintDefinition _second = Unique("UniqueEmail", "UserRegistered", "EmailChanged");
    readonly UniqueConstraintDefinition _third = Unique("UniqueEmail", "UserRegistered", "EmailChanged", "UserInvited");
    int _startedForTheFirstChange;
    int _startedForBothChanges;

    async Task Establish()
    {
        var failing = Substitute.For<IConstraintReindexObligationStorage>();
        failing.GetAll().Returns(_ => _obligations.GetAll());
        failing.Remove(Arg.Any<ConstraintReindexObligationId>()).Returns(Task.FromException(new InvalidOperationException()));
        _eventStoreStorage.ConstraintReindexObligations.Returns(failing);

        await StoreChange(_first, _second);
        await ReconcileTwice();
        _startedForTheFirstChange = _started.Count;
        await StoreChange(_second, _third);
        await ReconcileTwice();
        _startedForBothChanges = _started.Count;
        _eventStoreStorage.ConstraintReindexObligations.Returns(_obligations);
    }

    async Task Because() => await _reconciler.Reconcile();

    [Fact] void should_start_one_rebuild_for_the_first_change() => _startedForTheFirstChange.ShouldEqual(1);
    [Fact] void should_start_another_rebuild_for_the_second_change() => _startedForBothChanges.ShouldEqual(2);
    [Fact] void should_rebuild_for_the_latest_definition() => _started[1].Request.Changes.Single().Revision.ShouldEqual(Change(_third).Revision);
    [Fact] void should_not_rebuild_when_only_the_removal_is_left() => _started.Count.ShouldEqual(2);
    [Fact] async Task should_owe_nothing() => (await Owed()).ShouldBeEmpty();

    async Task StoreChange(UniqueConstraintDefinition former, UniqueConstraintDefinition current)
    {
        await _obligations.Save(new(ConstraintReindexObligationId.New(), [former.Name], [former], [], _time.Now));
        await _definitions.SaveDefinition(current);
    }

    async Task ReconcileTwice()
    {
        await _reconciler.Reconcile();
        EndJobs();
        await _reconciler.Reconcile();
        EndJobs();
    }
}
