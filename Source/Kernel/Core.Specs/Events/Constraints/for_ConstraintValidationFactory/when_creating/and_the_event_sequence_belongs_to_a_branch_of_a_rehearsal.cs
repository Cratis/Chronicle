// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintValidationFactory.when_creating;

public class and_the_event_sequence_belongs_to_a_branch_of_a_rehearsal : given.a_constraint_validation_factory
{
    static readonly BranchScope _scope = BranchScope.ForBranch("some-namespace", "Staging", "run-1");
    IConstraintValidation _result;

    void Establish()
    {
        _definitions.Add(_unique);
        _definitions.Add(_uniqueEventType);
    }

    async Task Because() => _result = await _factory.Create(new(EventSequenceId.Log, "some-event-store", _scope.ScopedNamespace));

    [Fact] void should_check_each_constraint_against_the_rehearsal_and_main() =>
        _result.Establish("some-event-source", "name-claimed", new System.Dynamic.ExpandoObject()).Validators.OfType<OriginConstraintValidator>().Count().ShouldEqual(4);

    [Fact] void should_read_the_constraints_of_the_rehearsal() => _eventStoreStorage.Received().GetNamespace((EventStoreNamespaceName)"some-namespace~staging");
    [Fact] void should_read_the_constraints_of_main() => _eventStoreStorage.Received().GetNamespace((EventStoreNamespaceName)"some-namespace");
}
