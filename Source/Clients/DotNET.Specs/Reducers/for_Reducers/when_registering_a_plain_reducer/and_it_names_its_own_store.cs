// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.for_EventStore.when_preparing_for_registration.given;

namespace Cratis.Chronicle.Reducers.for_Reducers.when_registering_a_plain_reducer;

public class and_it_names_its_own_store : an_explicit_store
{
    void Establish()
    {
        _options.ExplicitArtifacts.RegisterEventType<PlainEvent>().RegisterReducer<AttributedReducer>();
        _store = CreateStore();
    }

    async Task Because() => await _store.DiscoverAll();

    [Fact] void should_observe_the_event_log() => _store.Reducers.GetHandlerFor<AttributedReducer>().EventSequenceId.ShouldEqual(EventSequenceId.Log);

    public record Model(string Name);

    [EventStore("current")]
    public class AttributedReducer
    {
        public Model Handle(PlainEvent @event, Model? current) => new(@event.Name);
    }
}
