// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.ReadModels.for_SinkProvenanceCache;

public class when_a_route_retires_during_initialization : given.a_cached_database
{
    const string Route = "replaceable";

    readonly CancellationTokenSource _lifetime = new();
    readonly TaskCompletionSource _readStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<SinkProvenanceState> _read = new(TaskCreationOptions.RunContinuationsAsynchronously);
    ISinkProvenanceStorage _retiring;
    ISinkProvenanceStorage _retiredHandle;
    ISinkProvenanceStorage _freshHandle;
    Task<SinkProvenanceLease> _initializing;
    SinkProvenanceState _clean;
    Exception? _rejection;

    async Task Establish()
    {
        _clean = await _cached.ReadState();
        _retiring = Substitute.For<ISinkProvenanceStorage>();
        _retiring.ReadState().Returns(_ =>
        {
            _readStarted.TrySetResult();
            return _read.Task;
        });
        _retiredHandle = _cache.Bind(given.ReleasableRoute.Create(Route, _lifetime.Token), () => _retiring);
        _initializing = _retiredHandle.GetLease();
        await _readStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    async Task Because()
    {
        await _lifetime.CancelAsync();
        _read.SetResult(_clean);
        _rejection = await Catch.Exception(() => _initializing.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System));

        using var freshLifetime = new CancellationTokenSource();
        _freshHandle = _cache.Bind(given.ReleasableRoute.Create(Route, freshLifetime.Token), () => _raw);
        var freshLease = await _freshHandle.GetLease();
        _clock.Advance(TimeSpan.FromSeconds(3));
        await freshLease.Ensure().WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact] void should_refuse_the_late_initialization() => _rejection.ShouldBeOfExactType<ObjectDisposedException>();
    [Fact] void should_not_consult_the_retired_route_on_refresh() => _retiring.Received(1).ReadState();
    [Fact] void should_get_a_fresh_handle_for_the_same_logical_route() => ReferenceEquals(_freshHandle, _retiredHandle).ShouldBeFalse();

    void Destroy()
    {
        _read.TrySetResult(_clean);
        _lifetime.Dispose();
    }
}
