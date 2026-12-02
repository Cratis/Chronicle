// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.for_JobsManagerExtensions.given;

public class RecordingObserverJobLogger<T> : ILogger<T>
{
    readonly ConcurrentQueue<Entry> _entries = new();

    public IEnumerable<Entry> AtLevel(LogLevel level) => _entries.Where(entry => entry.Level == level);

    public void Clear() => _entries.Clear();

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (state is IEnumerable<KeyValuePair<string, object?>> values)
        {
            _entries.Enqueue(new(logLevel, exception, values.ToDictionary(value => value.Key, value => value.Value)));
        }
    }

    public record Entry(LogLevel Level, Exception? Exception, IReadOnlyDictionary<string, object?> Values)
    {
        public void ShouldHaveIdentity(ObserverKey key, JobType? jobType = null, JobId? jobId = null)
        {
            Values["ObserverId"].ShouldEqual(key.ObserverId);
            Values["EventStore"].ShouldEqual(key.EventStore);
            Values["Namespace"].ShouldEqual(key.Namespace);
            Values["EventSequenceId"].ShouldEqual(key.EventSequenceId);
            if (jobType is null)
            {
                Values.ContainsKey("JobType").ShouldBeFalse();
            }
            else
            {
                Values["JobType"].ShouldEqual(jobType);
            }

            if (jobId is null)
            {
                Values.ContainsKey("JobId").ShouldBeFalse();
            }
            else
            {
                Values["JobId"].ShouldEqual(jobId);
            }
        }
    }
}
