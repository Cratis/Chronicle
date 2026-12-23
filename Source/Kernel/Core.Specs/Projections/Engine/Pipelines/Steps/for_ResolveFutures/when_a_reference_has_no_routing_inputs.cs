// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.EventSequences;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_a_reference_has_no_routing_inputs : given.a_resolve_futures_step_over_a_real_grain
{
    ProjectionFuture _reference;

    void Establish()
    {
        var original = FutureAt(8);
        _reference = ProjectionFutureReference.From(original, Concepts.EventSequences.EventSequenceId.Log);
        _projectionFutures = Substitute.For<IProjectionFutures>();
        _projectionFutures.GetFuturesIfChanged(Arg.Any<ProjectionFuturesStamp?>()).Returns(new ProjectionFuturesSnapshot(new ProjectionFuturesStamp(Guid.Empty, 1), [_reference], 1));
        _projection.GenerationDelivery.Returns(EventGenerationDelivery.Pinned);
        var cursor = Substitute.For<IEventCursor>();
        cursor.MoveNext().Returns(true, false);
        cursor.Current.Returns([original.Event]);
        _eventSequenceStorage.GetRange(8, 8).Returns(cursor);
        KeyResolver withoutKeys = (_, _, _) => Task.FromResult(KeyResolverResult.Unresolvable());
        _child.GetKeyResolverFor(original.Event.Context.EventType).Returns(withoutKeys);
        _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);

        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ProjectionFutureReferences, 1)], 0, 0));
        _step = new ResolveFutures(_tracker, new ProjectionFuturesStore(_projectionFutures), _typeFormats, _objectComparer, _futureProtection, _logger, _eventSequenceStorage, _sink)
        {
            ClusterReleases = releases
        };
    }

    async Task Because() => await _step.Perform(_projection, _context);

    [Fact] void should_keep_the_future() => _projectionFutures.DidNotReceive().ResolveFuture(Arg.Any<ProjectionFutureId>());
    [Fact] void should_still_have_pending_futures() => _tracker.HasPending.ShouldBeTrue();
    [Fact] void should_not_project_the_event() => _child.DidNotReceive().OnNext(Arg.Any<ProjectionEventContext>());
    [Fact]
    void should_warn_about_the_missing_routing_inputs() => _logger.ReceivedCalls().Count(call =>
        call.GetMethodInfo().Name == nameof(ILogger.Log) &&
        LogLevel.Warning.Equals(call.GetArguments()[0]) &&
        call.GetArguments()[2]!.ToString()!.Contains(nameof(MissingRoutingInputsForProjectionFuture))).ShouldEqual(1);
}
