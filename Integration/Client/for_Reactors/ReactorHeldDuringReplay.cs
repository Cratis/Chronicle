// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Reactors;

namespace Cratis.Chronicle.Integration.for_Reactors;

[DependencyInjection.IgnoreConvention]
public class ReactorHeldDuringReplay(int holdAt) : IReactor
{
    readonly TaskCompletionSource _held = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _hasHeld;

    public ConcurrentQueue<(int Number, EventObservationState State)> Deliveries { get; } = new();

    public Task Held => _held.Task;

    public void Release() => _release.TrySetResult();

    public async Task OnSomeEvent(SomeEvent evt, EventContext ctx)
    {
        Deliveries.Enqueue((evt.Number, ctx.ObservationState));
        if (evt.Number == holdAt &&
            ctx.ObservationState.HasFlag(EventObservationState.Replay) &&
            Interlocked.Exchange(ref _hasHeld, 1) == 0)
        {
            _held.SetResult();
            await _release.Task;
        }
    }

    public async Task WaitTillDelivered(int number, TimeSpan? timeout = default) =>
        await ReadinessWait.Until(() => Task.FromResult(Deliveries.Any(_ => _.Number == number)), delivered => delivered, timeout);
}
