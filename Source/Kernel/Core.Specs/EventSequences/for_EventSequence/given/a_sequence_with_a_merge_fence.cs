// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.given;

public class a_sequence_with_a_merge_fence : an_idempotent_batch
{
    protected readonly Guid _token = Guid.NewGuid();
    protected readonly ManualClock _clock = new();

    protected override TimeProvider EventTimeProvider => _clock;

    async Task Establish() => await _eventSequence.FenceForMerge(_token, [_eventSourceId]);

    protected sealed class ManualClock : TimeProvider
    {
        long _timestamp;

        public DateTimeOffset Now { get; set; } = new(2026, 2, 3, 4, 5, 6, TimeSpan.Zero);

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _timestamp;

        public override DateTimeOffset GetUtcNow() => Now;

        public void Advance(TimeSpan elapsed) => _timestamp += elapsed.Ticks;
    }
}
