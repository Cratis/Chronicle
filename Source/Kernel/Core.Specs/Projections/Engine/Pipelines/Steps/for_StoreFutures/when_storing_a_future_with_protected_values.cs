// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_StoreFutures;

public class when_storing_a_future_with_protected_values : given.a_store_futures_step
{
    const string Content = "fictional-private-child-content";
    const string Subject = "fictional-private-subject";
    const string Parent = "fictional-private-parent-key";
    ProjectionFuture _stored;

    void Establish()
    {
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ProjectionFutureReferences, 1)], 0, 0));
        _step = new StoreFutures(_tracker, new ProjectionFuturesStore(_projectionFutures), _logger) { ClusterReleases = releases };
        _projection.EventSequenceId.Returns(EventSequenceId.Log);
        var future = CreateFuture();
        _context.AddDeferredFuture(future with
        {
            Event = future.Event with
            {
                Content = new { privateValue = Content }.AsExpandoObject(),
                Context = future.Event.Context with { Subject = Subject }
            },
            ParentKey = new Key(Parent, ArrayIndexers.NoIndexers),
            CanonicalParentKey = Parent
        });
        _projectionFutures.AddFuture(Arg.Do<ProjectionFuture>(stored => _stored = stored)).Returns(1);
    }

    async Task Because() => await _step.Perform(_projection, _context);

    [Fact] void should_store_the_event_sequence_of_the_projection() => _stored.EventSequenceId.ShouldEqual(EventSequenceId.Log);
    [Fact] void should_not_store_the_released_event_content() => ((IDictionary<string, object?>)_stored.Event.Content).ShouldBeEmpty();
    [Fact] void should_not_store_the_subject() => _stored.Event.Context.Subject.ShouldEqual(EventContext.Empty.Subject);
    [Fact] void should_not_store_the_protected_parent_key() => _stored.ParentKey.Value.ShouldBeNull();
    [Fact] void should_not_store_the_canonical_protected_parent_key() => _stored.CanonicalParentKey.ShouldBeNull();
}
