// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Projections.for_ProjectionFutures.given;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sinks;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_measuring_reads_and_retries : given.a_resolve_futures_step
{
    [Theory]
    [InlineData(null, 2)]
    [InlineData("still-pending", 2)]
    [InlineData("failed", 2)]
    [InlineData("resolved", 3)]
    public async Task should_report_list_reads_and_only_count_actual_retries(string? outcome, int reads)
    {
        using var telemetry = new FuturesTelemetry();
        var (grain, _) = await a_persisted_futures_store.CreateStore(telemetry, FuturesTelemetry.Key);
        var future = a_persisted_futures_store.Future(2, 12) with { EventSequenceId = EventSequenceId.Log };
        await grain.AddFuture(future);
        _projectionFutures.Configure().GetFuturesWithReferences().Returns(_ => grain.GetFuturesWithReferences());
        _projectionFutures.Configure().ResolveFuture(future.Id).Returns(_ => grain.ResolveFuture(future.Id));
        _tracker.HasPending = true;
        _projection.OwnEventTypes.Returns(outcome is null ? [] : [_context.EventType]);
        var child = ChildFor(future, outcome);
        _projection.ChildProjections.Returns([child]);
        ((IDictionary<string, object?>)_context.Changeset.CurrentState)[WellKnownProperties.ReadModelInstanceInitialized] = true;
        var step = new ResolveFutures(_tracker, new ProjectionFuturesStore(_projectionFutures), _typeFormats, _objectComparer, _futureProtection, _logger, _eventSequenceStorage, _sink, telemetry.Metrics, FuturesTelemetry.Key);

        await step.Perform(_projection, _context);

        await _projectionFutures.Received(reads).GetFuturesWithReferences();
        AssertListReadings(telemetry, reads, outcome == "resolved");
        AssertRetries(telemetry, outcome);
    }

    IProjection ChildFor(ProjectionFuture future, string? outcome)
    {
        var child = Substitute.For<IProjection>().ReleasingEventsAsStored();
        child.Parent.Returns(_projection);
        child.Path.Returns((ProjectionPath)"children");
        child.ChildrenPropertyPath.Returns(future.ChildPath);
        child.IdentifiedByProperty.Returns(future.IdentifiedByProperty);
        child.GetKeyResolverFor(future.Event.Context.EventType).Returns(Resolve);
        return child;

        Task<KeyResolverResult> Resolve(IEventSequenceStorage storage, ISink sink, AppendedEvent @event) => outcome switch
        {
            "resolved" => Task.FromResult(KeyResolverResult.Resolved(
                new Key(_context.Key.Value, new ArrayIndexers([new ArrayIndexer(future.ChildPath, future.IdentifiedByProperty, "child")])))),
            "failed" => Task.FromException<KeyResolverResult>(new InvalidOperationException()),
            _ => Task.FromResult(KeyResolverResult.Deferred(future))
        };
    }

    static void AssertListReadings(FuturesTelemetry telemetry, int reads, bool removed)
    {
        var listReads = telemetry.Readings(WellKnownMetricNames.ProjectionFuturesListReads);
        listReads.Length.ShouldEqual(reads);
        foreach (var reading in listReads)
        {
            reading.Value.ShouldEqual(1d);
            FuturesTelemetry.AssertIdentity(reading, FuturesTelemetry.Key);
        }

        var entries = telemetry.Readings(WellKnownMetricNames.ProjectionFuturesEntriesReturned);
        entries.Select(reading => reading.Value).ShouldEqual(removed ? [1d, 1d, 0d] : [1d, 1d]);
        foreach (var reading in entries) FuturesTelemetry.AssertIdentity(reading, FuturesTelemetry.Key);

        telemetry.Readings(WellKnownMetricNames.ProjectionFuturesPending).Select(reading => reading.Value)
            .ShouldEqual(removed ? [1d, 1d, 1d, 0d, 0d] : [1d, 1d, 1d]);
        telemetry.Readings(WellKnownMetricNames.ProjectionFuturesOldestPendingAge).Select(reading => reading.Value)
            .ShouldEqual(removed ? [12d, 12d, 12d, 0d, 0d] : [12d, 12d, 12d]);
        telemetry.Readings(WellKnownMetricNames.ProjectionFuturesResolved).Length.ShouldEqual(removed ? 1 : 0);
    }

    static void AssertRetries(FuturesTelemetry telemetry, string? outcome)
    {
        var retries = telemetry.Readings(WellKnownMetricNames.ProjectionFuturesStorageRetries);
        if (outcome is null)
        {
            retries.ShouldBeEmpty();
            return;
        }

        var retry = retries.Single();
        retry.Value.ShouldEqual(1d);
        FuturesTelemetry.AssertIdentity(retry, FuturesTelemetry.Key, "cratis.chronicle.projection.futures.outcome", outcome);
    }
}
