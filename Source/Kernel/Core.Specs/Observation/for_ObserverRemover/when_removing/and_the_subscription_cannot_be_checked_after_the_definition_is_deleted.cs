// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation.Reducers;

namespace Cratis.Chronicle.Observation.for_ObserverRemover.when_removing;

public class and_the_subscription_cannot_be_checked_after_the_definition_is_deleted : given.all_dependencies
{
    ReducerDefinition _original;
    ReducerDefinition? _stored;
    Exception _exception;

    void Establish()
    {
        _original = StoreReducerDefinition(EventSequenceId.Log);
        _stored = _original;
        _reducerDefinitions.Has(_original.Identifier).Returns(_ => _stored is not null);
        _reducerDefinitions.Delete(_original.Identifier).Returns(_ =>
        {
            _stored = null;
            return Task.CompletedTask;
        });
        _reducerDefinitions.Save(Arg.Any<ReducerDefinition>()).Returns(call =>
        {
            _stored = call.Arg<ReducerDefinition>();
            return Task.CompletedTask;
        });
        _observerInFirstNamespace.IsSubscribed().Returns(_ => _stored is null
            ? Task.FromException<bool>(new TimeoutException())
            : Task.FromResult(false));
    }

    async Task Because() => _exception = await Catch.Exception(Remove);

    [Fact] void should_fail() => _exception.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_keep_the_definition() => _stored.ShouldEqual(_original);
}
