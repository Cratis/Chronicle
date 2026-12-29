// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciler.when_reconciling;

/// <summary>
/// The index was not maintained for the original definition while the other one was in force, so it is stale even though
/// the definition is the same as before.
/// </summary>
public class and_the_definition_was_changed_back : given.an_event_store_that_can_owe_rebuilds
{
    readonly UniqueConstraintDefinition _original = Unique("UniqueEmail", "UserRegistered", "EmailChanged");

    async Task Establish()
    {
        await _definitions.SaveDefinition(_original);
        await StartKernel(stopsBeforeRebuilding: true);
        _ = _constraints.Register([Unique("UniqueEmail", "UserRegistered", "UserInvited")]);
        await StartKernel(stopsBeforeRebuilding: true);
        _ = _constraints.Register([_original]);
        await StartKernel();
    }

    async Task Because() => await _reconciler.Reconcile();

    [Fact] void should_start_one_rebuild() => _started.Count.ShouldEqual(1);
    [Fact] void should_rebuild_for_the_original_definition() => _started[0].Request.Changes.Single().Revision.ShouldEqual(Change(_original).Revision);
    [Fact] async Task should_owe_nothing() => (await Owed()).ShouldBeEmpty();
}
