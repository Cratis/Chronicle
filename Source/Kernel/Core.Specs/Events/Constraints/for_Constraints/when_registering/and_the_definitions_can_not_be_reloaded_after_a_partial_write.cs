// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events.Constraints.for_Constraints.when_registering;

/// <summary>
/// Until it is known which definitions were stored, a registration could write an earlier one back.
/// </summary>
public class and_the_definitions_can_not_be_reloaded_after_a_partial_write : for_ConstraintReindexReconciler.given.an_event_store_that_can_owe_rebuilds
{
    Exception _writeFailure;
    Exception _refusal;
    string[] _storedAfterTheRefusal;

    async Task Establish()
    {
        await _definitions.SaveDefinition(Unique("A", "UserRegistered"));
        await _definitions.SaveDefinition(Unique("B", "UserRegistered"));
        await StartKernel();
        _canSaveDefinition = saved => saved < 1;
        _canReadDefinitions = false;
        _writeFailure = await Catch.Exception(() => _constraints.Register([Unique("A", "UserRegistered", "EmailChanged"), Unique("B", "UserRegistered", "EmailChanged")]));
        _canSaveDefinition = _ => true;
        _refusal = await Catch.Exception(RegisterAnother);
        _storedAfterTheRefusal = await StoredNames();
        _canReadDefinitions = true;
    }

    async Task Because() => await RegisterAnother();

    [Fact] void should_report_why_the_definitions_could_not_be_stored() => _writeFailure.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_refuse_the_next_registration() => _refusal.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_store_nothing_for_the_refused_registration() => _storedAfterTheRefusal.ShouldContainOnly("A", "B");
    [Fact] async Task should_accept_a_registration_once_they_can_be_read() => (await StoredNames()).ShouldContainOnly("A", "B", "C");

    Task RegisterAnother() => _constraints.Register([Unique("C", "UserRegistered")]);

    async Task<string[]> StoredNames() => [.. (await _definitions.GetDefinitions()).Select(_ => _.Name.Value)];
}
