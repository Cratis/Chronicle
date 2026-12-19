// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Writes one cohort client's connection log to its own file, so a client that does not recover can be traced afterwards.
/// </summary>
/// <remarks>
/// Connection categories are kept from Information up: attempts, endpoints, handshake failures and reconnect back-off.
/// Every other client category is kept from Warning up, which bounds the file under a steady input.
/// </remarks>
internal sealed class CalibrationClientLog : ILoggerProvider
{
    const string ConnectionCategories = "Cratis.Chronicle.Connections";

    readonly StreamWriter _writer;
    readonly Lock _lock = new();

    /// <summary>Initializes a new instance of the <see cref="CalibrationClientLog"/> class.</summary>
    /// <param name="path">The log file, created or truncated.</param>
    internal CalibrationClientLog(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        _writer = new StreamWriter(path, append: false) { AutoFlush = true };
    }

    /// <inheritdoc/>
    public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_lock) _writer.Dispose();
    }

    /// <summary>Creates a logger factory that writes to a file per client.</summary>
    /// <param name="path">The log file.</param>
    /// <returns>The caller-owned logger factory.</returns>
    internal static ILoggerFactory CreateFactory(string path)
    {
        // A provider added after construction is owned, and disposed, by the factory.
        var factory = new LoggerFactory();
#pragma warning disable CA2000 // AddProvider transfers ownership: the factory disposes the provider.
        factory.AddProvider(new CalibrationClientLog(path));
#pragma warning restore CA2000
        return factory;
    }

    /// <summary>Decides whether an entry is kept.</summary>
    /// <param name="category">The logger category.</param>
    /// <param name="level">The entry level.</param>
    /// <returns>Whether the entry is written.</returns>
    internal static bool Keeps(string category, LogLevel level) =>
        level is not LogLevel.None &&
        level >= (category.StartsWith(ConnectionCategories, StringComparison.Ordinal) ? LogLevel.Information : LogLevel.Warning);

    void Write(string category, LogLevel level, string message, Exception? exception)
    {
        var line = $"{DateTimeOffset.UtcNow:O} {level} {category}: {message}";
        if (exception is not null) line += $" | {exception.GetType().Name}: {exception.Message.Split('\n', 2)[0].TrimEnd('\r')}";
        lock (_lock)
        {
            try
            {
                _writer.WriteLine(line);
            }
            catch (ObjectDisposedException)
            {
                // A client can still log while the cohort is being disposed.
            }
        }
    }

    sealed class Logger(CalibrationClientLog log, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => Keeps(category, logLevel);

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            log.Write(category, logLevel, formatter(state, exception), exception);
        }
    }
}
