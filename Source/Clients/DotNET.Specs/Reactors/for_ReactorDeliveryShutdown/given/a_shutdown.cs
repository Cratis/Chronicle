// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.for_ObserverStartPacer.given;

namespace Cratis.Chronicle.Reactors.for_ReactorDeliveryShutdown.given;

public class a_shutdown : Specification
{
    protected readonly StartClock _clock = new();
    protected TimeSpan? _waitLimit;
    readonly TaskCompletionSource _handlersMayFinish = new(TaskCreationOptions.RunContinuationsAsynchronously);
    ReactorDeliveryShutdown _shutdown;

    void Establish() => _shutdown = new(_clock, (_, limit) => _waitLimit = limit);

    void Destroy() => _handlersMayFinish.TrySetResult();

    protected void Stop() => _shutdown.Dispose();

    protected void StartHandling(TimeSpan? timeLeft, bool streamIsOpen = true) =>
        _ = _shutdown.Track(DeadlineIn(timeLeft), () => _shutdown.Run(_ => _handlersMayFinish.Task, CancellationToken.None), () => streamIsOpen);

    protected void Queue(TimeSpan timeLeft) => _ = _shutdown.Track(DeadlineIn(timeLeft), () => _handlersMayFinish.Task, () => true);

    protected Task Handle(TimeSpan timeLeft, Func<Task> handler) =>
        _shutdown.Track(DeadlineIn(timeLeft), () => _shutdown.Run(_ => handler(), CancellationToken.None), () => true);

    DateTimeOffset? DeadlineIn(TimeSpan? timeLeft) => _clock.GetUtcNow() + timeLeft;
}
