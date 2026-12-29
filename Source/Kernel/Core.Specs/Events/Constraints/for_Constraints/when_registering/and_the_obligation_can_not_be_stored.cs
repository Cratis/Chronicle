// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Storage.Events.Constraints;

namespace Cratis.Chronicle.Events.Constraints.for_Constraints.when_registering;

/// <summary>
/// Without the obligation the rebuild could be lost, so the registration fails before it changes anything.
/// </summary>
public class and_the_obligation_can_not_be_stored : for_ConstraintReindexReconciler.given.an_event_store_that_can_owe_rebuilds
{
    Exception _error;
    int _eventTypesAfterTheFailure;

    async Task Establish()
    {
        await _definitions.SaveDefinition(Unique("UniqueEmail", "UserRegistered"));
        await StartKernel();
        var failing = Substitute.For<IConstraintReindexObligationStorage>();
        failing.Save(Arg.Any<ConstraintReindexObligation>()).Returns(Task.FromException(new InvalidOperationException()));
        _eventStoreStorage.ConstraintReindexObligations.Returns(failing);
        _error = await Catch.Exception(Register);
        _eventTypesAfterTheFailure = (await _definitions.GetDefinitions()).OfType<UniqueConstraintDefinition>().Single().EventDefinitions.Count();
        _eventStoreStorage.ConstraintReindexObligations.Returns(_obligations);
    }

    async Task Because() => await Register();

    [Fact] void should_fail_the_registration() => _error.ShouldNotBeNull();
    [Fact] void should_not_store_the_definition() => _eventTypesAfterTheFailure.ShouldEqual(1);
    [Fact] void should_start_the_rebuild_when_registered_again() => StartedNames.ShouldContainOnly("UniqueEmail");
    [Fact] async Task should_owe_nothing() => (await Owed()).ShouldBeEmpty();

    Task Register() => _constraints.Register([Unique("UniqueEmail", "UserRegistered", "EmailChanged")]);
}
