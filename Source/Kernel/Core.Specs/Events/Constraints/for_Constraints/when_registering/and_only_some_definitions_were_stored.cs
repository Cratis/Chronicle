// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;

namespace Cratis.Chronicle.Events.Constraints.for_Constraints.when_registering;

/// <summary>
/// The definitions are stored one at a time, so a failed registration can leave some of them stored.
/// </summary>
public class and_only_some_definitions_were_stored : for_ConstraintReindexReconciler.given.an_event_store_that_can_owe_rebuilds
{
    Exception _error;
    string _stored;

    async Task Establish()
    {
        await _definitions.SaveDefinition(Unique("A", "UserRegistered"));
        await _definitions.SaveDefinition(Unique("B", "UserRegistered"));
        await StartKernel();
        _canSaveDefinition = saved => saved < 1;
        _error = await Catch.Exception(() => _constraints.Register([Unique("A", "UserRegistered", "EmailChanged"), Unique("B", "UserRegistered", "EmailChanged")]));
        _stored = (await _definitions.GetDefinitions()).OfType<UniqueConstraintDefinition>().Single(_ => _.EventDefinitions.Count() == 2).Name;
        await StartKernel();
    }

    async Task Because() => await _reconciler.Reconcile();

    [Fact] void should_fail_the_registration() => _error.ShouldNotBeNull();
    [Fact] void should_rebuild_only_the_definition_that_was_stored() => StartedNames.ShouldContainOnly(_stored);
    [Fact] async Task should_owe_nothing() => (await Owed()).ShouldBeEmpty();
}
