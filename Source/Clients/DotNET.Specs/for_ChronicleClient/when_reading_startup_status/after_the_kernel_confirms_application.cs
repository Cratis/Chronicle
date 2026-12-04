// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Projections;

namespace Cratis.Chronicle.for_ChronicleClient.when_reading_startup_status;

public class after_the_kernel_confirms_application : given.a_client_with_a_controlled_kernel
{
    readonly TaskCompletionSource _polling = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<RegistrationStatus> _applied = new(TaskCreationOptions.RunContinuationsAsynchronously);
    EventStoreStartupStatus _accepted;
    EventStoreStartupStatus _confirmed;
    DateTimeOffset _expected;

    void Establish() => _services.Projections.GetRegistrationStatus(Arg.Any<GetRegistrationStatusRequest>()).Returns(_ =>
    {
        _polling.TrySetResult();
        return _applied.Task;
    });

    async Task Because()
    {
        var open = OpenConnected();
        await _polling.Task.WaitAsync(_deadline, TimeProvider.System);
        _accepted = Read();
        _clock.Advance(TimeSpan.FromSeconds(1));
        _expected = _clock.GetUtcNow();
        _applied.SetResult(new() { State = RegistrationState.Applied });
        await open.WaitAsync(_deadline, TimeProvider.System);
        _confirmed = Read();
    }

    void Destroy() => _applied.TrySetResult(new() { State = RegistrationState.Applied });

    [Fact] void should_not_count_queue_acceptance_as_success() => _accepted.LastSuccessfulProjectionInteraction.ShouldBeNull();
    [Fact] void should_count_the_outstanding_status_call() => _accepted.OldestOutstandingProjectionCallAge.ShouldEqual(TimeSpan.Zero);
    [Fact] void should_record_the_time_of_the_applied_reply() => _confirmed.LastSuccessfulProjectionInteraction.ShouldEqual(_expected);
    [Fact] void should_stop_counting_the_replied_call() => _confirmed.OldestOutstandingProjectionCallAge.ShouldBeNull();
}
