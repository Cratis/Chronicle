// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.ReadModels.for_SinkProvenanceCache;

public class when_a_retired_route_initializes_with_a_restriction : given.a_cached_database
{
    readonly CancellationTokenSource _lifetime = new();
    readonly TaskCompletionSource<SinkProvenanceState> _read = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Task<SinkProvenanceLease> _initializing;
    SinkProvenanceState _restricted;
    Exception? _initializationError;
    Exception? _deliveryError;

    async Task Establish()
    {
        _restricted = (await _cached.ReadState()) with { Restricted = true };
        var retiring = Substitute.For<ISinkProvenanceStorage>();
        retiring.ReadState().Returns(_read.Task);
        var handle = _cache.Bind(given.ReleasableRoute.Create("retiring", _lifetime.Token), () => retiring);
        _initializing = handle.GetLease();
    }

    async Task Because()
    {
        await _lifetime.CancelAsync();
        _read.SetResult(_restricted);
        _initializationError = await Catch.Exception(() => _initializing.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System));
        _deliveryError = Catch.Exception(_lease.Check);
    }

    [Fact] void should_reject_the_retired_binding() => _initializationError.ShouldBeOfExactType<ObjectDisposedException>();
    [Fact] void should_deny_delivery_on_the_existing_clean_lease() => _deliveryError.ShouldBeOfExactType<InvalidOperationException>();

    void Destroy()
    {
        _read.TrySetResult(_restricted);
        _lifetime.Dispose();
    }
}
