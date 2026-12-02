// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Projections;

namespace Cratis.Chronicle.for_ChronicleClient.when_reading_startup_status;

public class during_reconnect_registration : given.a_client_with_a_controlled_kernel
{
    readonly TaskCompletionSource _oldStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<RegistrationStatus> _oldReply = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _newStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _newReply = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IEventStore _opened;
    EventStoreStartupStatus _disconnected;
    EventStoreStartupStatus _registering;
    EventStoreStartupStatus _afterOldReply;
    EventStoreStartupStatus _completed;

    async Task Establish()
    {
        _opened = await OpenConnected();
        _services.Projections.GetRegistrationStatus(Arg.Any<GetRegistrationStatusRequest>()).Returns(
            _ =>
            {
                _oldStarted.TrySetResult();
                return _oldReply.Task;
            },
            _ => Task.FromResult(new RegistrationStatus { State = RegistrationState.Applied }));
        _services.Projections.Register(Arg.Any<RegisterRequest>()).Returns(
            _ => Task.CompletedTask,
            _ =>
            {
                _newStarted.TrySetResult();
                return _newReply.Task;
            });
    }

    async Task Because()
    {
        var prior = _opened.Projections.Register();
        await _oldStarted.Task.WaitAsync(_deadline, TimeProvider.System);
        await _connection.Lifecycle.Disconnected().WaitAsync(_deadline, TimeProvider.System);
        _disconnected = Read();
        var reconnect = _connection.Lifecycle.Connected();
        await _newStarted.Task.WaitAsync(_deadline, TimeProvider.System);
        _registering = Read();
        _oldReply.SetResult(new() { State = RegistrationState.Applied });
        await prior.WaitAsync(_deadline, TimeProvider.System);
        _afterOldReply = Read();
        _newReply.SetResult();
        await reconnect.WaitAsync(_deadline, TimeProvider.System);
        _completed = Read();
    }

    void Destroy()
    {
        _oldReply.TrySetResult(new() { State = RegistrationState.Applied });
        _newReply.TrySetResult();
    }

    [Fact] void should_invalidate_previous_readiness_on_disconnect() => _disconnected.State.ShouldEqual(EventStoreStartupState.Connecting);
    [Fact] void should_preserve_outstanding_calls_on_disconnect() => _disconnected.OldestOutstandingProjectionCallAge.ShouldEqual(TimeSpan.Zero);
    [Fact] void should_report_registration_in_progress() => _registering.State.ShouldEqual(EventStoreStartupState.Registering);
    [Fact] void should_include_the_blocked_projection() => _registering.PendingArtifacts.ShouldContain(RegistrationArtifactKind.Projection);
    [Fact] void should_exclude_the_completed_event_types() => _registering.PendingArtifacts.ShouldNotContain(RegistrationArtifactKind.EventType);
    [Fact] void should_exclude_the_completed_event_sources() => _registering.PendingArtifacts.ShouldNotContain(RegistrationArtifactKind.EventSource);
    [Fact] void should_not_credit_the_previous_connections_reply() => _afterOldReply.LastSuccessfulProjectionInteraction.ShouldBeNull();
    [Fact] void should_not_be_ready_while_the_new_registration_is_still_pending() => _afterOldReply.State.ShouldEqual(EventStoreStartupState.Registering);
    [Fact] void should_complete_after_this_connections_registration() => _completed.State.ShouldEqual(EventStoreStartupState.Completed);
    [Fact] void should_have_no_work_pending_when_completed() => _completed.PendingArtifacts.ShouldBeEmpty();
}
