// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.for_EventStore.when_registering_all;

public class and_the_connection_drops_after_the_event_types_only : given.an_event_store_with_a_projection_that_cannot_be_built
{
    void Establish()
    {
        SetField("_registrationMode", RegistrationMode.EventTypesOnly);
        SetAutoProperty("Projections", Substitute.For<IProjections>());

        // The old connection accepts the event types and is gone before the reactors start.
        _eventStore.EventTypes.Register().Returns(_ =>
        {
            _connectionLifecycle.RenewConnectionId();
            return Task.CompletedTask;
        });
    }

    Task Because() => _eventStore.RegisterAll();

    [Fact] void should_register_the_event_types() => _eventStore.EventTypes.Received(1).Register();
    [Fact] void should_leave_the_reactors_to_the_pass_on_the_new_connection() => _eventStore.Reactors.DidNotReceive().Register();
}
