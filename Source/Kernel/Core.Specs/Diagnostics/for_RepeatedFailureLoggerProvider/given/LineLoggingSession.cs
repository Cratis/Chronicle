// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Diagnostics.for_RepeatedFailureLog.given;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Diagnostics.for_RepeatedFailureLoggerProvider.given;

internal sealed class LineLoggingSession : IDisposable
{
    internal const string Category = "Observer";
    static readonly string _summaryCategory = typeof(RepeatedFailureLog).FullName!;
    readonly TimerCapture _timer = new();
    readonly RecordingLoggerProvider _sink = new();
    readonly RepeatedFailureLoggerProvider _provider;
    bool _disposed;

    public LineLoggingSession(int seconds = 3, int maxLines = RepeatedLineLog.DefaultMaxLines, int maxBytes = RepeatedLineLog.DefaultMaxRetainedBytes)
    {
        _provider = new(
            _sink,
            new RepeatedFailureLog(RepeatedFailureLog.DefaultWindow, 1, Clock),
            new RepeatedLineLog(TimeSpan.FromSeconds(seconds), Clock, maxLines, maxBytes),
            _timer);
        Logger = ForCategory(Category);
    }

    public ManualTime Clock { get; } = new();

    public TimeSpan PollInterval => _timer.Period;

    public ILogger Logger { get; }

    public string[] WrittenLines => [.. _sink.Entries.Where(entry => entry.Category != _summaryCategory).Select(entry => entry.Message)];

    public (LogLevel Level, long Count, string Category, string Message, double Seconds)[] Summaries =>
        [.. _sink.StructuredEntriesFor(_summaryCategory).Select(ToSummary)];

    public ILogger ForCategory(string category) => _provider.CreateLogger(category);

    public void Poll() => _timer.Fire();

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _provider.Dispose();
            _sink.Dispose();
        }
    }

    static (LogLevel Level, long Count, string Category, string Message, double Seconds) ToSummary((LogLevel Level, IReadOnlyDictionary<string, object?> Values) entry) =>
        (entry.Level, (long)entry.Values["Suppressed"]!, (string)entry.Values["Category"]!, (string)entry.Values["Message"]!, (double)entry.Values["Seconds"]!);

    sealed class TimerCapture : TimeProvider
    {
        TimerCallback? _callback;

        public TimeSpan Period { get; private set; }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _callback = callback;
            Period = period;
            return Substitute.For<ITimer>();
        }

        public void Fire() => _callback!(null);
    }
}
