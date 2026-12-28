// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_generation_is_pinned;

public class and_a_future_rereads_the_event : given.a_projection_with_generations
{
    [Theory]
    [InlineData(EventGenerationDelivery.Compatibility)]
    [InlineData(EventGenerationDelivery.Pinned)]
    public async Task should_deliver_the_same_generation_and_values_as_the_live_event(EventGenerationDelivery delivery)
    {
        var live = Event(_second, "fictional-released-name");
        var storedType = delivery == EventGenerationDelivery.Pinned ? new EventType(_second.Id, 1) : _second;
        var stored = Event(storedType, "fictional-protected-name");
        _release.Release(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>(), Arg.Any<IEnumerable<AppendedEvent>>()).Returns([live]);
        _eventCompliance.ReleaseReportingErasure(stored, Arg.Any<JsonSchema>()).Returns(live);
        _projection = await _factory.Create("store", "namespace", _definition with { GenerationDelivery = delivery }, _readModel, _schemas);
        var original = new ProjectionFuture(
            ProjectionFutureId.New(),
            _projection.Identifier,
            live,
            PropertyPath.Root,
            "items",
            "id",
            "id",
            new Key("parent", ArrayIndexers.NoIndexers),
            DateTimeOffset.UnixEpoch);
        var future = ProjectionFutureReference.From(original, _projection.EventSequenceId);
        var cursor = Substitute.For<IEventCursor>();
        cursor.Current.Returns([stored]);
        cursor.MoveNext().Returns(true, false);
        _sequence.GetRange(live.Context.SequenceNumber, live.Context.SequenceNumber).Returns(cursor);

        var reread = await new ProjectionFutureHydrator(_sequence).Read(_projection, future);

        reread!.Context.EventType.ShouldEqual(live.Context.EventType);
        ((IDictionary<string, object?>)reread.Content)["name"].ShouldEqual(((IDictionary<string, object?>)live.Content)["name"]);
    }
}
