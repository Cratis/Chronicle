// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_ObserverRemover.when_removing;

public class and_an_earlier_removal_stopped_before_the_reducer_definition : given.all_dependencies
{
    ObserverRemovalResult _result;
    Exception? _firstFailure;

    async Task Establish()
    {
        var observerExists = true;
        _observerDefinitions.Has(_observerId).Returns(_ => observerExists);
        _firstNamespaceStorage.Observers.Get(_observerId).Returns(_ => observerExists ? ObserverState.Empty with { Identifier = _observerId } : ObserverState.Empty);
        _secondNamespaceStorage.Observers.Get(_observerId).Returns(_ => observerExists ? ObserverState.Empty with { Identifier = _observerId } : ObserverState.Empty);
        _observerDefinitions.When(definitions => definitions.Delete(_observerId)).Do(_ => observerExists = false);
        StoreReducerDefinition(EventSequenceId.Log);
        _definitionsCacheClient.Invalidate(_eventStore, _observerId).Returns(Task.FromException(new InvalidOperationException()), Task.CompletedTask);

        _firstFailure = await Catch.Exception(Remove);
    }

    async Task Because() => _result = await Remove();

    [Fact] void should_have_interrupted_the_first_removal() => _firstFailure.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_report_the_retry_as_removed() => _result.Outcome.ShouldEqual(ObserverRemovalOutcome.Removed);
    [Fact] async Task should_finish_deleting_the_reducer_definition() => await _reducerDefinitions.Received(1).Delete(_observerId.Value);
}
