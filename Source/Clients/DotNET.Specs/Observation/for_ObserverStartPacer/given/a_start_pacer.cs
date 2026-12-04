// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ObserverStartPacer.given;

public class a_start_pacer : Specification
{
    protected static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);
    protected static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(1);
    protected readonly StartClock _clock = new();

    private protected ObserverStartPacer CreatePacer(int slots, TimeSpan? jitter = null) => new(
        new ObserverStartPacingOptions { MaxConcurrentStarts = slots, StartSettleTime = SettleTime, MaxStartJitter = jitter ?? TimeSpan.Zero },
        _clock,
        () => 1);
}
