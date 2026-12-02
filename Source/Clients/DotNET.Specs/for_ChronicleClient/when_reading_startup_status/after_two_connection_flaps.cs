// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.EventStores;

namespace Cratis.Chronicle.for_ChronicleClient.when_reading_startup_status;

public class after_two_connection_flaps : given.a_client_with_a_controlled_kernel
{
    readonly TaskCompletionSource _passStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<CommandResult> _releasePass = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly InlineConnectionLifecycle _lifecycle = new();
    IEventStore _opened;
    EventStoreStartupStatus _status;

    async Task Establish()
    {
        _connection.Lifecycle.Returns(_lifecycle);
        _opened = await Open().WaitAsync(_deadline, TimeProvider.System);
        _services.EventStores.EnsureEventStore(Arg.Any<EnsureEventStoreRequest>()).Returns(_ =>
        {
            _passStarted.TrySetResult();
            return _releasePass.Task;
        });
    }

    async Task Because()
    {
        // Hold the admitted registration before its first pass so the first reconnect can share it.
        var held = new HeldContinuation();
        Task registration;
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(held);
        try
        {
            registration = _opened.RegisterAll();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
        try
        {
            // Raise notifications inline so each reconnect joins the flight before the test advances.
            await _lifecycle.Disconnected();
            var firstReconnect = _lifecycle.Connected();
            await _lifecycle.Disconnected();
            held.Resume();

            // The pass has started in the second disconnect's epoch. Let it succeed after reconnecting.
            await _passStarted.Task.WaitAsync(_deadline, TimeProvider.System);
            var secondReconnect = _lifecycle.Connected();
            ReleasePass();
            await Task.WhenAll(registration, firstReconnect, secondReconnect).WaitAsync(_deadline, TimeProvider.System);
            _status = Read();
        }
        finally
        {
            held.Resume();
            ReleasePass();
        }
    }

    [Fact] void should_register_successfully_for_the_current_connection() => _opened.Registration.IsSuccess.ShouldBeTrue();
    [Fact] void should_report_completed_for_the_current_connection() => _status.State.ShouldEqual(EventStoreStartupState.Completed);
    [Fact] void should_report_projection_evidence_for_the_current_connection() => _status.LastSuccessfulProjectionInteraction.ShouldEqual(_clock.GetUtcNow());

    void ReleasePass() => _releasePass.TrySetResult(CommandResult.Success(Guid.Empty));

    sealed class InlineConnectionLifecycle : IConnectionLifecycle
    {
        public event Connected? OnConnected;
        public event Disconnected? OnDisconnected;

        public bool IsConnected { get; private set; } = true;
        public ConnectionId ConnectionId { get; private set; } = ConnectionId.New();

        public Task Connected()
        {
            IsConnected = true;
            return Task.WhenAll((OnConnected?.GetInvocationList() ?? []).Cast<Connected>().Select(handler => handler()));
        }

        public async Task Disconnected()
        {
            IsConnected = false;
            await Task.WhenAll((OnDisconnected?.GetInvocationList() ?? []).Cast<Disconnected>().Select(handler => handler()));
            ConnectionId = ConnectionId.New();
        }
    }

    sealed class HeldContinuation : SynchronizationContext
    {
        Action? _resume;

        public override void Post(SendOrPostCallback d, object? state) => _resume = () => d(state);

        public void Resume() => Interlocked.Exchange(ref _resume, null)?.Invoke();
    }
}
