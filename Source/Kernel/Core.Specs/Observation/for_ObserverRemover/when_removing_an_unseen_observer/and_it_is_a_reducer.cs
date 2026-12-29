// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;

namespace Cratis.Chronicle.Observation.for_ObserverRemover.when_removing_an_unseen_observer;

public class and_it_is_a_reducer : given.all_dependencies
{
    ObserverRemovalResult _result;

    void Establish() => StoreReducerDefinition(EventSequenceId.Log);

    async Task Because() => _result = await _remover.RemoveUnseen(_eventStore, _observerId, EventSequenceId.Log);

    [Fact] void should_report_the_observer_removed() => _result.Outcome.ShouldEqual(ObserverRemovalOutcome.Removed);
    [Fact] Task should_remove_the_observer_definition() => _observerDefinitions.Received(1).Delete(_observerId);
    [Fact] Task should_keep_the_reducer_definition() => _reducerDefinitions.DidNotReceive().Delete(Arg.Any<ReducerId>());
}
