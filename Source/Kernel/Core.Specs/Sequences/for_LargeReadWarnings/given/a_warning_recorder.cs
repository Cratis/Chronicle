// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Diagnostics.Load;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Sequences.for_LargeReadWarnings.given;

public class a_warning_recorder : Specification
{
    protected const string Operation = nameof(AppendedEvent.FromSequenceNumber);

    protected IOptionsMonitor<ChronicleOptions> _options;
    protected ManualTimeProvider _clock;
    protected List<Dictionary<string, object?>> _logs;
    protected List<(long Value, KeyValuePair<string, object?>[] Tags)> _counts;

    LargeReadWarnings _warnings;
    Meter _meter;
    MeterListener _listener;

    void Establish()
    {
        _options = Substitute.For<IOptionsMonitor<ChronicleOptions>>();
        SetThresholds(1, 0);
        _clock = new();
        _logs = [];
        _counts = [];
        _meter = new(Concepts.WellKnown.MeterName);
        _listener = new()
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter == _meter && instrument.Name == WellKnownMetricNames.EventSequenceLargeReads)
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            }
        };
        _listener.SetMeasurementEventCallback<long>((_, count, tags, _) => _counts.Add((count, tags.ToArray())));
        _listener.Start();
        _warnings = new(_options, new WarningLogger(_logs), _clock, _meter);
    }

    void Destroy()
    {
        _listener.Dispose();
        _meter.Dispose();
    }

    protected void SetThresholds(int events, int characters) => _options.CurrentValue.Returns(new ChronicleOptions
    {
        Events = new() { LargeReadWarningEvents = events, LargeReadWarningContentCharacters = characters }
    });

    protected void Reply(params AppendedEvent[] events) =>
        _warnings.Check(Operation, "store", "namespace", "sequence", 42, events, true, false);

    protected static AppendedEvent Event(ulong sequenceNumber, string content) =>
        new("id", new(default!, "type", "private-source", sequenceNumber, "stream-type", "stream-id", default, default, [], default!, [], Concepts.Events.EventHash.NotSet, Concepts.Events.EventObservationState.None), content, "private-original", [], []);

    sealed class WarningLogger(List<Dictionary<string, object?>> logs) : ILogger<LargeReadWarnings>
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning && state is IEnumerable<KeyValuePair<string, object?>> fields)
            {
                logs.Add(fields.Where(field => field.Key != "{OriginalFormat}").ToDictionary());
            }
        }
    }
}
