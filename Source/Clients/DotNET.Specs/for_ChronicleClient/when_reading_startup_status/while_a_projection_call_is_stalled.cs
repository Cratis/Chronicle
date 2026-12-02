// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Projections;

namespace Cratis.Chronicle.for_ChronicleClient.when_reading_startup_status;

public class while_a_projection_call_is_stalled : given.a_client_with_a_controlled_kernel
{
    static readonly TimeSpan _elapsed = TimeSpan.FromSeconds(7);
    readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    EventStoreStartupStatus _initial;
    EventStoreStartupStatus _later;

    void Establish() => _services.Projections.Register(Arg.Any<RegisterRequest>()).Returns(_ =>
    {
        _started.TrySetResult();
        return _release.Task;
    });

    async Task Because()
    {
        var opening = OpenConnected();
        await _started.Task.WaitAsync(_deadline, TimeProvider.System);
        _initial = Read();
        _clock.Advance(_elapsed);
        _later = await Task.Run(() => Read()).WaitAsync(_deadline, TimeProvider.System);
        _release.SetResult();
        await opening.WaitAsync(_deadline, TimeProvider.System);
    }

    void Destroy() => _release.TrySetResult();

    [Fact] void should_report_a_just_started_call_as_zero_age() => _initial.OldestOutstandingProjectionCallAge.ShouldEqual(TimeSpan.Zero);
    [Fact] void should_report_the_elapsed_monotonic_age() => _later.OldestOutstandingProjectionCallAge.ShouldEqual(_elapsed);
    [Fact] void should_not_mark_a_stalled_call_as_successful() => _later.LastSuccessfulProjectionInteraction.ShouldBeNull();
    [Fact] void should_not_initiate_another_call() => _services.Projections.Received(1).Register(Arg.Any<RegisterRequest>());
}
