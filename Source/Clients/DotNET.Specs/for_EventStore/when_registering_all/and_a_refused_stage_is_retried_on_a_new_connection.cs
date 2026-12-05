// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.for_EventStore.when_registering_all;

/// <summary>
/// What a kernel accepted is only known for the connection it accepted it on. The kernel behind a new connection
/// may have lost it, so a registration there starts over, however often the previous one was retried.
/// </summary>
public class and_a_refused_stage_is_retried_on_a_new_connection : given.an_event_store_with_a_projection_that_cannot_be_built
{
    volatile bool _kernelRecovered;
    int _sentBeforeReconnecting;

    void Establish()
    {
        _registrationRetry.MaxAttempts = 1;
        _clientArtifacts.Projections.Returns([typeof(BuildableProjection)]);
        _eventStore.Seeding.Register().Returns(_ => _kernelRecovered ? Task.CompletedTask : Task.FromException(new("the kernel refused the seeding call")));
    }

    async Task Because()
    {
        await _projections.Discover();
        await _connectionLifecycle.Connected();
        await Catch.Exception(_eventStore.RegisterAll);

        // The background retry keeps going on the same connection until the connection drops.
        await _connectionLifecycle.Disconnected();
        await _eventStore.PendingBackgroundRegistrationRetry!;
        _sentBeforeReconnecting = _eventStore.EventTypes.ReceivedCalls().Count();

        _kernelRecovered = true;
        await _connectionLifecycle.Connected();
        await _eventStore.RegisterAll();
    }

    [Fact] void should_send_the_accepted_stage_once_on_the_first_connection() => _sentBeforeReconnecting.ShouldEqual(1);
    [Fact] void should_send_the_accepted_stage_again_on_the_new_connection() => _eventStore.EventTypes.Received(2).Register();
    [Fact] void should_register_successfully() => _eventStore.Registration.IsSuccess.ShouldBeTrue();
}
