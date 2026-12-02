// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Projections;

namespace Cratis.Chronicle.for_ChronicleClient.when_reading_startup_status;

public class when_projection_calls_overlap : given.a_client_with_a_controlled_kernel
{
    static readonly TimeSpan _elapsed = TimeSpan.FromSeconds(8);
    readonly TaskCompletionSource _older = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _newer = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly InvalidOperationException _failure = new();
    IEventStore _opened;
    DateTimeOffset? _previousSuccess;
    EventStoreStartupStatus _overlap;
    EventStoreStartupStatus _afterNewer;
    EventStoreStartupStatus _afterBoth;
    Exception _caught;

    async Task Establish()
    {
        _opened = await OpenConnected();
        _previousSuccess = Read().LastSuccessfulProjectionInteraction;
        _services.Projections.Register(Arg.Any<RegisterRequest>()).Returns(_ => _older.Task, _ => _newer.Task);
        _services.Projections.GetRegistrationStatus(Arg.Any<GetRegistrationStatusRequest>()).Returns(_ => Task.FromResult<RegistrationStatus>(null!));
    }

    async Task Because()
    {
        var older = _opened.Projections.Register();
        _clock.Advance(_elapsed);
        var newer = _opened.Projections.Register();
        _overlap = Read();
        _newer.SetResult();
        await newer.WaitAsync(_deadline, TimeProvider.System);
        _afterNewer = Read();
        _older.SetException(_failure);
        _caught = await Catch.Exception(() => older.WaitAsync(_deadline, TimeProvider.System));
        _afterBoth = Read();
    }

    void Destroy()
    {
        _newer.TrySetResult();
        _older.TrySetResult();
    }

    [Fact] void should_report_the_oldest_call_age() => _overlap.OldestOutstandingProjectionCallAge.ShouldEqual(_elapsed);
    [Fact] void should_keep_the_older_call_after_the_newer_one_returns() => _afterNewer.OldestOutstandingProjectionCallAge.ShouldEqual(_elapsed);
    [Fact] void should_not_refresh_success_from_an_unknown_registration_status() => _afterNewer.LastSuccessfulProjectionInteraction.ShouldEqual(_previousSuccess);
    [Fact] void should_surface_the_projection_failure() => _caught.ShouldBeSame(_failure);
    [Fact] void should_clear_the_age_after_the_last_call_faults() => _afterBoth.OldestOutstandingProjectionCallAge.ShouldBeNull();
    [Fact] void should_not_refresh_success_on_failure() => _afterBoth.LastSuccessfulProjectionInteraction.ShouldEqual(_previousSuccess);
}
