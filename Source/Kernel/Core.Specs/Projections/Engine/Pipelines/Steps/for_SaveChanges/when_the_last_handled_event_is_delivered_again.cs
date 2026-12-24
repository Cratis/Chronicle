// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.InMemory.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges;

[PerFactSpecificationLifecycle]
public class when_the_last_handled_event_is_delivered_again : DeclarationLanguage.for_LanguageService.given.a_runtime_language_service
{
    const string KeyedByEventSource = """
        from Changed
          count age
        """;

    const string KeyedByEventProperty = """
        from Changed key name
          count age
        """;

    const string KeyedByEventSourceWithChildren = """
        from Changed
          count age
        children notes identified by id
          from NoteAdded key id
            parent $eventSourceId
            name = name
        """;

    InMemorySink _sink;

    void Establish()
    {
        _schemas = [.. _schemas, new EventTypeSchema((EventType)"NoteAdded", EventTypeOwner.Client, EventTypeSource.Code, _schemas[0].Schema)];
        _sink = new InMemorySink(_readModel, new TypeFormats());
    }

    void Destroy() => _sink.Dispose();

    [Theory]
    [InlineData(KeyedByEventSource)]
    [InlineData(KeyedByEventProperty)]
    [InlineData(KeyedByEventSourceWithChildren)]
    public async Task should_count_it_once(string body)
    {
        await Compile(body);
        await Deliver(1);
        await Deliver(2);
        await Deliver(2);

        Convert.ToInt64(((IDictionary<string, object?>)_sink.Collection.Values.Single())["age"]).ShouldEqual(2L);
    }

    async Task Deliver(ulong sequenceNumber)
    {
        var incoming = new AppendedEvent(
            EventContext.EmptyWithEventSourceId("alert") with { EventType = (EventType)"Changed", SequenceNumber = sequenceNumber },
            new { name = "shared" }.AsExpandoObject());
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), incoming, new ExpandoObject());
        var context = new ProjectionEventContext(Key.Undefined, incoming, changeset, _projection.GetOperationTypeFor(incoming.Context.EventType), false);
        ICanPerformProjectionPipelineStep[] steps =
        [
            new ResolveKey(_eventSequenceStorage, _sink, new TypeFormats(), NullLogger<ResolveKey>.Instance),
            new SetInitialState(_sink, NullLogger<SetInitialState>.Instance),
            new HandleEvent(_eventSequenceStorage, _sink, NullLogger<HandleEvent>.Instance),
            new SaveChanges(_sink, Substitute.For<IChangesetStorage>(), true, NullLogger<SaveChanges>.Instance)
        ];
        foreach (var step in steps)
        {
            context = await step.Perform(_projection, context);
        }
    }
}
