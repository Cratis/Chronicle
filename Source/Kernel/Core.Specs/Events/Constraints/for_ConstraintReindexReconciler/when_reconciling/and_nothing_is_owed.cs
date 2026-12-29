// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciler.when_reconciling;

/// <summary>
/// An upgraded event store has constraints and no obligations. Upgrading must not rebuild every index.
/// </summary>
public class and_nothing_is_owed : given.an_event_store_that_can_owe_rebuilds
{
    async Task Establish()
    {
        await _definitions.SaveDefinition(Unique("UniqueEmail", "UserRegistered"));
        await StartKernel();
    }

    async Task Because() => await _reconciler.Reconcile();

    [Fact] void should_not_start_a_rebuild() => _started.ShouldBeEmpty();
}
