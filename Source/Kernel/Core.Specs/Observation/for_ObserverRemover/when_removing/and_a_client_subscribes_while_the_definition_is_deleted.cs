// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation.Reducers;

namespace Cratis.Chronicle.Observation.for_ObserverRemover.when_removing;

public class and_a_client_subscribes_while_the_definition_is_deleted : given.all_dependencies
{
    ReducerDefinition _original;
    ReducerDefinition? _stored;

    void Establish()
    {
        _original = StoreReducerDefinition(EventSequenceId.Log);
        _stored = _original;
        var subscribed = false;
        _observerInSecondNamespace.IsSubscribed().Returns(_ => subscribed);
        _reducerDefinitions.Has(_original.Identifier).Returns(_ => _stored is not null);
        _reducerDefinitions.When(storage => storage.Delete(_original.Identifier)).Do(_ =>
        {
            _stored = null;
            subscribed = true;
        });
        _reducerDefinitions.When(storage => storage.Save(Arg.Any<ReducerDefinition>())).Do(call => _stored = call.Arg<ReducerDefinition>());
    }

    Task Because() => Remove();

    [Fact] void should_keep_the_original_definition_available_to_the_subscriber() => _stored.ShouldEqual(_original);
}
