// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;

namespace Cratis.Chronicle.Events.Constraints.for_Constraints.when_registering;

/// <summary>
/// The rebuild for the definition that was stored can be settled before the next registration, which writes every definition.
/// </summary>
public class and_another_constraint_is_registered_after_a_partial_write : for_ConstraintReindexReconciler.given.an_event_store_that_can_owe_rebuilds
{
    string _stored;

    async Task Establish()
    {
        await _definitions.SaveDefinition(Unique("A", "UserRegistered"));
        await _definitions.SaveDefinition(Unique("B", "UserRegistered"));
        await StartKernel();
        _canSaveDefinition = saved => saved < 1;
        await Catch.Exception(() => _constraints.Register([Unique("A", "UserRegistered", "EmailChanged"), Unique("B", "UserRegistered", "EmailChanged")]));
        _canSaveDefinition = _ => true;
        _stored = (await Changed()).Single();
        await _reconciler.Reconcile();
        EndJobs();
    }

    async Task Because() => await _constraints.Register([Unique("C", "UserRegistered")]);

    [Fact] async Task should_keep_the_definition_that_was_stored() => (await Changed()).ShouldContainOnly(_stored);
    [Fact] void should_rebuild_only_for_what_was_stored() => StartedNames.ShouldContainOnly(_stored, "C");

    async Task<string[]> Changed() =>
        [.. (await _definitions.GetDefinitions()).OfType<UniqueConstraintDefinition>().Where(_ => _.EventDefinitions.Count() == 2).Select(_ => _.Name.Value)];
}
