// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.EventStores;
using Cratis.Chronicle.Registrations;

namespace Cratis.Chronicle.for_EventStore.when_reregistering_after_disconnect;

/// <summary>
/// Every client of a kernel that comes back reconnects at about the same time. A registration that is already
/// running when that happens has to be run again for the new connection, but after the registration backoff, so
/// the clients do not all register in the same instant.
/// </summary>
public class and_a_reconnect_joins_an_in_flight_run : given.a_registered_store
{
    TaskCompletionSource _started;
    TaskCompletionSource<CommandResult> _reply;
    TaskCompletionSource<TimeSpan> _waiting;
    TaskCompletionSource _waited;
    TimeSpan _delay;
    int _sentWhileWaiting;

    void Establish()
    {
        _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _reply = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _waiting = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _waited = new(TaskCreationOptions.RunContinuationsAsynchronously);
        SetField("_registrationBackoff", new RegistrationBackoff(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(30), () => 0.5));
        _store.RegistrationRejoinDelay = delay =>
        {
            _waiting.TrySetResult(delay);
            return _waited.Task;
        };
        _services.EventStores.EnsureEventStore(Arg.Any<EnsureEventStoreRequest>()).Returns(_ =>
        {
            _started.TrySetResult();
            return _reply.Task;
        });
    }

    async Task Because()
    {
        var run = _store.RegisterAll();
        await _started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await _connection.Lifecycle.Disconnected();
        var joined = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _connection.Lifecycle.OnConnected -= _store.RegisterAfterConnect;
        _connection.Lifecycle.OnConnected += () =>
        {
            var registration = _store.RegisterAfterConnect();
            joined.SetResult();
            return registration;
        };
        var reconnect = _connection.Lifecycle.Connected();
        await joined.Task.WaitAsync(TimeSpan.FromSeconds(5));
        _reply.SetResult(CommandResult.Success(Guid.NewGuid()));

        _delay = await _waiting.Task.WaitAsync(TimeSpan.FromSeconds(5));
        _sentWhileWaiting = EnsuredEventStores();
        _waited.SetResult();
        await Task.WhenAll(run, reconnect).WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact] void should_wait_for_the_jittered_backoff() => _delay.ShouldEqual(TimeSpan.FromSeconds(1.5));
    [Fact] void should_not_register_again_while_waiting() => _sentWhileWaiting.ShouldEqual(1);
    [Fact] void should_register_for_the_reconnected_kernel_after_waiting() => EnsuredEventStores().ShouldEqual(2);
    [Fact] void should_publish_the_registration_as_successful() => _store.Registration.IsSuccess.ShouldBeTrue();

    int EnsuredEventStores() => _services.EventStores.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(IEventStores.EnsureEventStore));

    void SetField(string name, object value) => typeof(EventStore).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(_store, value);
}
