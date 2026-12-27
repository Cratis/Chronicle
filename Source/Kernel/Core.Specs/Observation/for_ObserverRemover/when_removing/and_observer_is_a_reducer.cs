// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Observation.for_ObserverRemover.when_removing;

public class and_observer_is_a_reducer : given.all_dependencies
{
    void Establish() => StoreReducerDefinition(EventSequenceId.Log);

    Task Because() => Remove();

    [Fact] void should_delete_the_reducer_definition_after_the_observer_definition_and_cache_entry() => Received.InOrder(() =>
    {
        _observerDefinitions.Delete(_observerId);
        _definitionsCacheClient.Invalidate(_eventStore, _observerId);
        _reducerDefinitions.Delete(_observerId.Value);
    });
}
