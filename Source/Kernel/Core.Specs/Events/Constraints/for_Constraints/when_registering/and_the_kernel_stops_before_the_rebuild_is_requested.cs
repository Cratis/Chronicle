// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events.Constraints.for_Constraints.when_registering;

/// <summary>
/// A client registers the same definitions after the restart, which is no change. Only the obligation knows that the index is stale.
/// </summary>
public class and_the_kernel_stops_before_the_rebuild_is_requested : for_ConstraintReindexReconciler.given.an_event_store_that_can_owe_rebuilds
{
    int _startedByRepeatedRegistration;

    async Task Establish()
    {
        await _definitions.SaveDefinition(Unique("UniqueEmail", "UserRegistered"));
        await StartKernel(stopsBeforeRebuilding: true);
        _ = _constraints.Register([Unique("UniqueEmail", "UserRegistered", "EmailChanged")]);
        await StartKernel();
        await _constraints.Register([Unique("UniqueEmail", "UserRegistered", "EmailChanged")]);
        _startedByRepeatedRegistration = _started.Count;
    }

    async Task Because() => await _reconciler.Reconcile();

    [Fact] void should_not_start_the_rebuild_from_the_repeated_registration() => _startedByRepeatedRegistration.ShouldEqual(0);
    [Fact] void should_start_the_rebuild() => StartedNames.ShouldContainOnly("UniqueEmail");
    [Fact] async Task should_owe_nothing() => (await Owed()).ShouldBeEmpty();
}
