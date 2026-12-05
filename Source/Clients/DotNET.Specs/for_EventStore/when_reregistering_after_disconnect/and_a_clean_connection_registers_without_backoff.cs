// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.EventStores;

namespace Cratis.Chronicle.for_EventStore.when_reregistering_after_disconnect;

public class and_a_clean_connection_registers_without_backoff : when_preparing_for_registration.given.an_explicit_store
{
    int _backoffWaits;

    void Establish()
    {
        _auto = true;
        _options.RegistrationRetry = new()
        {
            InitialDelay = TimeSpan.FromSeconds(2),
            MaximumDelay = TimeSpan.FromSeconds(30)
        };
        _store = CreateStore();
        _store.RegistrationRejoinDelay = _ =>
        {
            _backoffWaits++;
            return Task.CompletedTask;
        };
    }

    Task Because() => _connection.Lifecycle.Connected();

    [Fact] void should_ensure_the_event_store() => _services.EventStores.Received(1).EnsureEventStore(Arg.Any<EnsureEventStoreRequest>());
    [Fact] void should_register_successfully() => _store.Registration.IsSuccess.ShouldBeTrue();
    [Fact] void should_not_wait_for_backoff() => _backoffWaits.ShouldEqual(0);
}
