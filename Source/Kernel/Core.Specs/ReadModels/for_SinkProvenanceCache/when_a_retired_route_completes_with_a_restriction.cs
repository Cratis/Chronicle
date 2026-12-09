// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.ReadModels.for_SinkProvenanceCache;

public class when_a_retired_route_completes_with_a_restriction : given.a_cached_database
{
    readonly CancellationTokenSource _lifetime = new();
    readonly TaskCompletionSource<SinkProvenanceState> _committed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _revoked = new(TaskCreationOptions.RunContinuationsAsynchronously);
    CancellationTokenRegistration _registration;
    int _releaseStarted;
    SinkProvenanceState _restricted;
    Task<SinkProvenanceState> _completion;
    Exception? _rejection;
    SinkProvenanceState _observed;

    async Task Establish()
    {
        var clean = await _cached.ReadState();
        _restricted = clean with { Restricted = true };
        var retiring = Substitute.For<ISinkProvenanceStorage>();
        retiring.ReadState().Returns(clean);
        retiring.CompleteInventory(true).Returns(_ => _committed.Task);
        var handle = _cache.Bind(given.ReleasableRoute.Create("retiring", () => Volatile.Read(ref _releaseStarted) != 0, _lifetime.Token), () => retiring);
        await handle.GetLease();
        _registration = _lease.Revoked.Register(() => _revoked.TrySetResult());
        _completion = handle.CompleteInventory(true);

        // Close admission without notifying the cache yet, as when storage is still releasing the handle.
        Volatile.Write(ref _releaseStarted, 1);
    }

    async Task Because()
    {
        _committed.SetResult(_restricted);
        _rejection = await Catch.Exception(() => _completion.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System));
        await _lifetime.CancelAsync();
        _clock.Advance(TimeSpan.FromSeconds(3));
        _observed = await _cached.ReadState().WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact] void should_reject_the_completion() => _rejection.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_retain_the_restriction_after_a_clean_refresh() => _observed.Restricted.ShouldBeTrue();
    [Fact] async Task should_revoke_existing_leases() => await _revoked.Task.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);

    void Destroy()
    {
        _registration.Dispose();
        _lifetime.Dispose();
    }
}
