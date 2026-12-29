// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelCore;

using System.Collections.Concurrent;
using Configuration = KernelCore::Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Integration.Clustering.for_OwnerlessPartitionReplay.given;

/// <summary>
/// A two silo cluster of its own that records the names of the logged events, used only to know when a repair gave up.
/// </summary>
public class OwnerlessReplayFixture : ClusteringFixture, ILoggerProvider
{
    readonly ConcurrentQueue<string> _events = new();

    /// <summary>Gets the connection string of the MongoDB both silos use.</summary>
    public string MongoUrl { get; private set; } = string.Empty;

    public bool HasLogged(string eventName) => _events.Contains(eventName);

    public ILogger CreateLogger(string categoryName) => new Recorder(_events);

    public void Dispose() => GC.SuppressFinalize(this);

    protected override void ConfigureFixtureServices(IServiceCollection services) => services.AddSingleton<ILoggerProvider>(this);

    protected override void ConfigureStorage(Configuration.IChronicleBuilder builder, string mongoUrl)
    {
        MongoUrl = mongoUrl;
        base.ConfigureStorage(builder, mongoUrl);
    }

    sealed class Recorder(ConcurrentQueue<string> events) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (eventId.Name is { } name) events.Enqueue(name);
        }
    }
}
