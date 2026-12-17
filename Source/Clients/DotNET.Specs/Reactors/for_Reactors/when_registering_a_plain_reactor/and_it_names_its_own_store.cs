// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.for_EventStore.when_preparing_for_registration.given;
using Cratis.Chronicle.Registrations;

namespace Cratis.Chronicle.Reactors.for_Reactors.when_registering_a_plain_reactor;

public class and_it_names_its_own_store : an_explicit_store
{
    void Establish()
    {
        _options.ExplicitArtifacts.RegisterEventType<PlainEvent>()
            .RegisterReactor<AttributedReactor>()
            .RegisterReactor<ConfiguredReactor>(ReactorRegistrationOptions.FromEventStore("current"));
        _store = CreateStore();
    }

    async Task Because() => await _store.DiscoverAll();

    [Theory]
    [InlineData(typeof(AttributedReactor))]
    [InlineData(typeof(ConfiguredReactor))]
    public void should_observe_the_event_log(Type reactor) => _store.Reactors.GetHandlerFor(reactor).EventSequenceId.ShouldEqual(EventSequenceId.Log);

    [EventStore("current")]
    public class AttributedReactor
    {
        public void Receive(PlainEvent @event) { }
    }

    public class ConfiguredReactor
    {
        public void Receive(PlainEvent @event) { }
    }
}
