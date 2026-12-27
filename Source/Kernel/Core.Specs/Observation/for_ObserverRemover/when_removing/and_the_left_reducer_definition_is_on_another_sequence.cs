// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_ObserverRemover.when_removing;

public class and_the_left_reducer_definition_is_on_another_sequence : given.all_dependencies
{
    ObserverRemovalResult _result;

    void Establish()
    {
        ForgetObserverRegistration();
        StoreReducerDefinition(EventSequenceId.Outbox);
        var observer = Substitute.For<IObserver>();
        ObserverIs(observer, ObserverRunningState.Disconnected, true);
        _grainFactory.GetGrain<IObserver>(new ObserverKey(_observerId, _eventStore, _firstNamespace, EventSequenceId.Outbox)).Returns(observer);
    }

    async Task Because() => _result = await Remove();

    [Fact] void should_refuse_because_a_client_is_subscribed_on_the_stored_sequence() => _result.Outcome.ShouldEqual(ObserverRemovalOutcome.ObserverSubscribed);
}
