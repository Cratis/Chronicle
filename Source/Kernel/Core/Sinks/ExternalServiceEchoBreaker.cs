// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Captures;
using Cratis.Chronicle.Concepts.Auditing;

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// Represents a circuit breaker for the loop that forms when a state written to an external service is captured from it again, which
/// changes the state, which is written again.
/// </summary>
/// <remarks>
/// <para>
/// A polled capture names the external service and the route it read in its causation. A write caused by a capture of the very service
/// it is written to is an echo candidate. Comparing the computed state with the state read back ends an echo that converges; this breaker
/// ends one that does not: when the writes for one key of one service, each caused by a capture of that same service, repeat
/// <see cref="Threshold"/> times within <see cref="Window"/>, the breaker trips and the partition is parked until the window has passed.
/// </para>
/// <para>
/// A write caused by anything else resets the count, because a real change is not an echo.
/// </para>
/// </remarks>
/// <param name="timeProvider">The <see cref="TimeProvider"/>.</param>
public class ExternalServiceEchoBreaker(TimeProvider? timeProvider = null)
{
    /// <summary>
    /// The number of repeated writes that trips the breaker.
    /// </summary>
    public const int Threshold = 5;

    /// <summary>
    /// The time in which the repeated writes must happen to trip the breaker.
    /// </summary>
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(5);

    readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    readonly ConcurrentDictionary<(string Service, string Key), Queue<DateTimeOffset>> _writes = new();

    /// <summary>
    /// Check whether a causation chain contains the causation of a capture that polled a given external service.
    /// </summary>
    /// <param name="causation">The causation chain of the event being applied.</param>
    /// <param name="service">The name of the external service.</param>
    /// <returns>True when a capture of the service is in the chain.</returns>
    public static bool IsCapturedFrom(IEnumerable<Causation> causation, string service) =>
        causation.Any(_ => _.Type == CaptureCausation.Type &&
            _.Properties.TryGetValue(CaptureCausation.ExternalService, out var name) &&
            string.Equals(name, service, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Record a write and tell whether the breaker allows it.
    /// </summary>
    /// <param name="service">The name of the external service.</param>
    /// <param name="key">The key of the instance.</param>
    /// <param name="causation">The causation chain of the event being applied.</param>
    /// <param name="scope">What keeps the counts apart, such as the event store and namespace the sink belongs to.</param>
    /// <returns>False when the writes repeat and the breaker has tripped.</returns>
    public bool TryRecordWrite(string service, string key, IEnumerable<Causation> causation, string scope = "")
    {
        var id = ($"{scope}/{service}", key);
        if (!IsCapturedFrom(causation, service))
        {
            _writes.TryRemove(id, out _);
            return true;
        }

        var now = _timeProvider.GetUtcNow();
        var queue = _writes.GetOrAdd(id, _ => new Queue<DateTimeOffset>());
        lock (queue)
        {
            while (queue.Count > 0 && now - queue.Peek() > Window) queue.Dequeue();
            if (queue.Count >= Threshold) return false;
            queue.Enqueue(now);
            return true;
        }
    }
}
