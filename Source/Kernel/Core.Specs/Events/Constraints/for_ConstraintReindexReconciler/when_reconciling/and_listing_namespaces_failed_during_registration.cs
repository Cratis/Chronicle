// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciler.when_reconciling;

/// <summary>
/// The failure is not reported to the client, whose definitions are stored.
/// </summary>
public class and_listing_namespaces_failed_during_registration : given.an_event_store_that_can_owe_rebuilds
{
    int _owedAfterTheRegistration;

    async Task Establish()
    {
        _namespaces.GetAll().Returns(Task.FromException<IEnumerable<EventStoreNamespaceName>>(new InvalidOperationException()));
        await _constraints.Register([Unique("UniqueEmail", "UserRegistered")]);
        _owedAfterTheRegistration = (await Owed()).Count;
        _namespaces.GetAll().Returns([First]);
    }

    async Task Because() => await _reconciler.Reconcile();

    [Fact] void should_owe_the_rebuild_after_the_registration() => _owedAfterTheRegistration.ShouldEqual(1);
    [Fact] void should_start_the_rebuild() => StartedNames.ShouldContainOnly("UniqueEmail");
    [Fact] async Task should_owe_nothing() => (await Owed()).ShouldBeEmpty();
}
