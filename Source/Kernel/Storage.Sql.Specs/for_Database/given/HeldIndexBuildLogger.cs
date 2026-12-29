// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.Sql.for_Database.given;

/// <summary>
/// Holds a background index build at the point where it logs, until it is released.
/// </summary>
public sealed class HeldIndexBuildLogger : ILogger<EventSequenceMigrator>, IDisposable
{
    readonly ManualResetEventSlim _released = new();
    readonly TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Gets a task that completes when the build is being held.
    /// </summary>
    public Task Reached => _reached.Task;

    public void Release() => _released.Set();

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        _reached.TrySetResult();
        _released.Wait(TimeSpan.FromSeconds(30));
    }

    public void Dispose() => _released.Dispose();
}
