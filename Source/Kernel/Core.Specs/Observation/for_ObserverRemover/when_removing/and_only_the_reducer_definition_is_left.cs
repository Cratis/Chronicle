// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_ObserverRemover.when_removing;

public class and_only_the_reducer_definition_is_left : given.all_dependencies
{
    ObserverRemovalResult _result;

    void Establish()
    {
        ForgetObserverRegistration();
        StoreReducerDefinition(EventSequenceId.Log);
    }

    async Task Because() => _result = await Remove();

    [Fact] void should_report_the_observer_as_removed() => _result.Outcome.ShouldEqual(ObserverRemovalOutcome.Removed);
    [Fact] async Task should_delete_the_reducer_definition() => await _reducerDefinitions.Received(1).Delete(_observerId.Value);
}
