// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Projections.for_ProjectionFutures.given;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers;

public class when_rejecting_a_later_creation_candidate : Specification
{
    static readonly EventType _child = new("child-updated", 1);
    static readonly EventType _creation = new("child-created", 1);
    const string Source = "arbitrary-application-source";
    const string Path = "Root(projection).children";

    [Theory]
    [InlineData("first", false)]
    [InlineData("first", true)]
    [InlineData("retry", false)]
    [InlineData("retry", true)]
    [InlineData("in-memory-release", false)]
    [InlineData("in-memory-release", true)]
    public async Task should_report_the_rejected_candidate_without_the_event_source(string attempt, bool fromCursor)
    {
        using var telemetry = new FuturesTelemetry();
        var key = FuturesTelemetry.Key;
        var logger = new ScopeLessLogger();
        var resolvers = new KeyResolvers(logger, telemetry.Metrics);
        var storage = ConfigureHistory(fromCursor);
        var projection = CreateChildProjection();
        var resolve = resolvers.FromParentHierarchy(projection, resolvers.FromEventSourceId, resolvers.FromEventSourceId, "id");
        var @event = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(_child, 5);
        @event = @event with { Context = @event.Context with { EventStore = key.EventStore, Namespace = key.Namespace, EventSourceId = Source } };

        using var release = attempt == "in-memory-release" ? ParentKeyResolutionScope.ForDeferredRelease(10) : null;
        using var pass = attempt == "retry" ? ParentKeyResolutionScope.ForStoredFuturesPass(10) : null;
        using var retry = attempt == "retry" ? ParentKeyResolutionScope.ForStoredRetry() : null;
        await resolve(storage, Substitute.For<ISink>(), @event);

        var warning = logger.Warnings.Single();
        warning["EventStore"].ShouldEqual(key.EventStore.Value);
        warning["Namespace"].ShouldEqual(key.Namespace.Value);
        warning["ProjectionPath"].ShouldEqual(Path);
        warning["EventType"].ShouldEqual(_child.Id.Value);
        warning["CreationSeq"].ShouldEqual(8UL);
        warning["CurrentSeq"].ShouldEqual(5UL);
        warning["Attempt"].ShouldEqual(attempt);
        warning.Values.ShouldNotContain(value => value?.ToString()?.Contains(Source, StringComparison.Ordinal) is true);

        var rejected = telemetry.Readings(WellKnownMetricNames.ProjectionFuturesRejectedCreationCandidates).Single();
        rejected.Value.ShouldEqual(1d);
        FuturesTelemetry.AssertIdentity(rejected, key, "cratis.chronicle.projection.futures.attempt", attempt);
    }

    static IEventSequenceStorage ConfigureHistory(bool fromCursor)
    {
        var storage = Substitute.For<IEventSequenceStorage>();

        // The cursor path guards its returned event independently of the position reported by the head query.
        EventSequenceNumber head = fromCursor ? 3UL : 8UL;
        storage.GetHeadSequenceNumber(Arg.Any<IEnumerable<EventType>>(), (EventSourceId)Source).Returns(head);
        storage.GetRange(head, head, (EventSourceId)Source, Arg.Any<IEnumerable<EventType>>()).Returns(
            new MaterializedEventCursor([AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(_creation, 8)]));
        return storage;
    }

    static IProjection CreateChildProjection()
    {
        var root = Substitute.For<IProjection>().ReleasingEventsAsStored();
        root.OwnEventTypes.Returns([]);
        var descendant = Substitute.For<IProjection>().ReleasingEventsAsStored();
        descendant.OwnEventTypes.Returns([_child]);
        var projection = Substitute.For<IProjection>().ReleasingEventsAsStored();
        projection.Identifier.Returns(FuturesTelemetry.Key.ProjectionId);
        projection.Path.Returns((ProjectionPath)Path);
        projection.HasParent.Returns(true);
        projection.Parent.Returns(root);
        projection.ChildrenPropertyPath.Returns((PropertyPath)"children");
        projection.ChildProjections.Returns([descendant]);
        projection.EventTypes.Returns([_child, _creation]);
        return projection;
    }

    sealed class ScopeLessLogger : ILogger<KeyResolvers>
    {
        public List<IReadOnlyDictionary<string, object?>> Warnings { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning && state is IEnumerable<KeyValuePair<string, object?>> fields)
            {
                Warnings.Add(fields.ToDictionary(StringComparer.OrdinalIgnoreCase));
            }
        }
    }
}
