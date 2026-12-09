// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_SinkProvenanceCache;

public class when_delivery_binds_during_route_retirement : given.a_cached_database
{
    readonly CancellationTokenSource _lifetime = new();
    readonly TaskCompletionSource _retired = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Exception? _bindError;

    async Task Establish()
    {
        var route = _cache.Bind(given.ReleasableRoute.Create("retiring", _lifetime.Token), () => _raw);
        await route.GetLease();
        await _lease.Ensure();
    }

    async Task Because()
    {
        var retirement = new Thread(Retire) { IsBackground = true };
        _lease.Deliver(() =>
        {
            retirement.Start();

            // The retirement thread only waits when unregistering from the entry held by this delivery.
            // Wait for that lock contention, not an assumed delay between cancellation and re-entry.
            SpinWait.SpinUntil(() => retirement.ThreadState.HasFlag(ThreadState.WaitSleepJoin), TimeSpan.FromSeconds(5)).ShouldBeTrue();

            // Bound the callback's wait so a lock inversion fails the spec without hanging the runner.
            var bind = Task.Run(() => _cache.Bind("from-delivery", () => _raw));
            _bindError = Catch.Exception(() => bind.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System).GetAwaiter().GetResult());
        });
        await _retired.Task.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact] void should_allow_binding_from_the_delivery_callback() => _bindError.ShouldBeNull();

    void Destroy() => _lifetime.Dispose();

    void Retire()
    {
        try
        {
            _lifetime.Cancel();
            _retired.SetResult();
        }
        catch (Exception exception)
        {
            _retired.SetException(exception);
        }
    }
}
