// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Registrations;

namespace Cratis.Chronicle.for_EventStore.when_registering_all;

/// <summary>
/// The old connection accepts the event types and starts going down before the reactors start: it is no longer
/// connected, but its disconnect handlers still run, so it has not been given a new identifier yet. That pass must
/// fail rather than report success without reactors; the pass on the new connection registers the event types first.
/// </summary>
public class and_the_connection_drops_after_the_event_types_only : given.an_event_store_with_a_projection_that_cannot_be_built
{
    readonly TaskCompletionSource _disconnectHandled = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly List<ConnectionId> _eventTypesSentOn = [];
    readonly List<ConnectionId> _reactorsStartedOn = [];
    Task _disconnecting = Task.CompletedTask;
    Exception _staleFailure = null!;
    int _reactorsStartedOnStaleConnection;

    void Establish()
    {
        SetField("_registrationMode", RegistrationMode.EventTypesOnly);
        SetAutoProperty("Projections", Substitute.For<IProjections>());
        _connectionLifecycle.OnDisconnected += () => _disconnectHandled.Task;

        _eventStore.EventTypes.Register().Returns(_ =>
        {
            _eventTypesSentOn.Add(_connectionLifecycle.ConnectionId);
            if (_eventTypesSentOn.Count == 1)
            {
                _disconnecting = _connectionLifecycle.Disconnected();
            }

            return Task.CompletedTask;
        });
        _eventStore.Reactors.Register().Returns(_ =>
        {
            _reactorsStartedOn.Add(_connectionLifecycle.ConnectionId);
            return Task.CompletedTask;
        });
    }

    async Task Because()
    {
        await _connectionLifecycle.Connected();
        _staleFailure = await Catch.Exception(_eventStore.RegisterAll);
        _reactorsStartedOnStaleConnection = _reactorsStartedOn.Count;

        _disconnectHandled.SetResult();
        await _disconnecting;
        await _connectionLifecycle.Connected();
        await _eventStore.RegisterAll();
    }

    [Fact] void should_fail_the_pass_on_the_dropped_connection() => _staleFailure.ShouldBeOfExactType<RegistrationConnectionChanged>();
    [Fact] void should_not_start_reactors_on_the_dropped_connection() => _reactorsStartedOnStaleConnection.ShouldEqual(0);
    [Fact] void should_succeed_on_the_new_connection() => _eventStore.Registration.Failure.ShouldBeNull();
    [Fact] void should_register_the_event_types_again_for_the_new_connection() => _eventTypesSentOn.Count.ShouldEqual(2);
    [Fact] void should_register_the_event_types_on_a_new_connection() => _eventTypesSentOn[1].ShouldNotEqual(_eventTypesSentOn[0]);
    [Fact] void should_start_the_reactors_once() => _reactorsStartedOn.Count.ShouldEqual(1);
    [Fact] void should_start_the_reactors_on_the_connection_that_has_the_event_types() => _reactorsStartedOn[0].ShouldEqual(_eventTypesSentOn[1]);
}
