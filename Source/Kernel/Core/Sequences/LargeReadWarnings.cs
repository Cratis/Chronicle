// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Counts oversized event replies and logs at most one warning per operation per minute.
/// </summary>
[Singleton]
internal sealed partial class LargeReadWarnings : ILargeReadWarnings
{
    static readonly Meter _meter = new(WellKnown.MeterName);
    static readonly TimeSpan _warningInterval = TimeSpan.FromMinutes(1);

    readonly IOptionsMonitor<ChronicleOptions> _options;
    readonly ILogger<LargeReadWarnings> _logger;
    readonly TimeProvider _timeProvider;
    readonly Counter<long> _largeReads;
    readonly ConcurrentDictionary<string, WarningWindow> _windows = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="LargeReadWarnings"/> class.
    /// </summary>
    /// <param name="options">The current Chronicle options.</param>
    /// <param name="logger">The logger to warn through.</param>
    /// <param name="timeProvider">The source of elapsed time.</param>
    public LargeReadWarnings(IOptionsMonitor<ChronicleOptions> options, ILogger<LargeReadWarnings> logger, TimeProvider timeProvider)
        : this(options, logger, timeProvider, _meter)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="LargeReadWarnings"/> class with a specific meter.</summary>
    /// <param name="options">The current Chronicle options.</param>
    /// <param name="logger">The logger to warn through.</param>
    /// <param name="timeProvider">The source of elapsed time.</param>
    /// <param name="meter">The meter to record on.</param>
    internal LargeReadWarnings(IOptionsMonitor<ChronicleOptions> options, ILogger<LargeReadWarnings> logger, TimeProvider timeProvider, Meter meter)
    {
        _options = options;
        _logger = logger;
        _timeProvider = timeProvider;
        _largeReads = meter.CreateCounter<long>(
            WellKnownMetricNames.EventSequenceLargeReads,
            WellKnownMetricNames.EventSequenceLargeReadsUnit,
            "Unpaged event replies exceeding a large-read warning threshold");
    }

    /// <inheritdoc/>
    public void Check(string operation, string eventStore, string @namespace, string eventSequenceId, ulong requestedFrom, IReadOnlyList<AppendedEvent> reply, bool eventSourceFiltered, bool eventTypesFiltered)
    {
        if (operation is not (nameof(AppendedEvent.ForEventSourceIdAndEventTypes) or nameof(AppendedEvent.FromSequenceNumberWithErasedProperties) or nameof(AppendedEvent.FromSequenceNumber))) return;

        var settings = _options.CurrentValue.Events;
        var count = reply.Count;
        if (count == 0 || (settings.LargeReadWarningEvents <= 0 && settings.LargeReadWarningContentCharacters <= 0)) return;

        long characters = 0;
        for (var i = 0; i < count; i++)
        {
            characters += reply[i].Content.Length;
        }

        var exceedsEvents = settings.LargeReadWarningEvents > 0 && count > settings.LargeReadWarningEvents;
        var exceedsCharacters = settings.LargeReadWarningContentCharacters > 0 && characters > settings.LargeReadWarningContentCharacters;
        if (!exceedsEvents && !exceedsCharacters) return;

        _largeReads.Add(1, new KeyValuePair<string, object?>(WellKnownTelemetryAttributes.EventSequenceReadOperation, operation));
        var window = _windows.GetOrAdd(operation, static _ => new());
        if (window.TryAdmit(_timeProvider, count, characters, out var suppressed))
        {
            Warn(
                _logger,
                operation,
                eventStore,
                @namespace,
                eventSequenceId,
                requestedFrom,
                reply[0].Context.SequenceNumber,
                reply[^1].Context.SequenceNumber,
                count,
                characters,
                eventSourceFiltered,
                eventTypesFiltered,
                suppressed.Count,
                suppressed.MaxEvents,
                suppressed.MaxCharacters);
        }
    }

    sealed class WarningWindow
    {
        readonly Lock _lock = new();
        long? _start;
        (long Count, int MaxEvents, long MaxCharacters) _suppressed;

        internal bool TryAdmit(TimeProvider clock, int events, long characters, out (long Count, int MaxEvents, long MaxCharacters) suppressed)
        {
            lock (_lock)
            {
                var now = clock.GetTimestamp();
                if (_start is { } start && clock.GetElapsedTime(start, now) < _warningInterval)
                {
                    _suppressed = (_suppressed.Count + 1, Math.Max(_suppressed.MaxEvents, events), Math.Max(_suppressed.MaxCharacters, characters));
                    suppressed = default;
                    return false;
                }

                suppressed = _suppressed;
                _suppressed = default;
                _start = now;
                return true;
            }
        }
    }
}
