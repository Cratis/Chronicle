// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.MongoDB.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Bson.Serialization;

namespace Cratis.Chronicle.Storage.MongoDB.Jobs.for_JobStateSerializer.when_round_tripping;

public class a_partition_replay_proof : Specification
{
    static readonly EventType _eventType = new("order-placed", 2U);
    JobStateSerializer _serializer;
    JobStateWithLastHandledEvent _result;
    JobStateWithLastHandledEvent _withoutFilters;
    JobStateWithLastHandledEvent _older;

    void Establish() => _serializer = new JobStateSerializer(Substitute.For<IJobTypes>());

    void Because()
    {
        var document = new BsonDocument();
        using (var writer = new BsonDocumentWriter(document))
        {
            _serializer.Serialize(
                BsonSerializationContext.CreateRoot(writer),
                new BsonSerializationArgs { NominalType = typeof(JobStateWithLastHandledEvent) },
                new JobStateWithLastHandledEvent
                {
                    Id = JobId.New(),
                    Type = new("observer-job"),
                    Status = JobStatus.Running,
                    AllReadEventsAcknowledged = true,
                    ReadModelReplaced = true,
                    EventTypesRead = [_eventType],
                    FiltersApplied = new ObserverDurableSubscriptionFilters(["audited"], "order", "invoicing")
                });
        }

        _result = Read(document);

        document.Contains("filtersApplied").ShouldBeTrue();
        document.Remove("filtersApplied");
        _withoutFilters = Read(document);

        foreach (var name in new[] { "allReadEventsAcknowledged", "eventTypesRead", "readModelReplaced" })
        {
            document.Contains(name).ShouldBeTrue();
            document.Remove(name);
        }
        _older = Read(document);
    }

    [Fact] void should_keep_the_acknowledgement() => _result.AllReadEventsAcknowledged.ShouldBeTrue();
    [Fact] void should_keep_that_the_read_model_was_replaced() => _result.ReadModelReplaced.ShouldBeTrue();
    [Fact] void should_keep_the_event_types_read() => _result.EventTypesRead.ShouldContainOnly(_eventType);
    [Fact] void should_keep_the_tags_applied() => _result.FiltersApplied!.Tags.ShouldContainOnly("audited");
    [Fact] void should_keep_the_event_source_type_applied() => _result.FiltersApplied!.EventSourceType.ShouldEqual("order");
    [Fact] void should_keep_the_event_stream_type_applied() => _result.FiltersApplied!.EventStreamType.ShouldEqual("invoicing");
    [Fact] void should_keep_the_acknowledgement_when_only_the_filters_are_missing() => _withoutFilters.AllReadEventsAcknowledged.ShouldBeTrue();
    [Fact] void should_read_missing_filters_as_not_recorded() => _withoutFilters.FiltersApplied.ShouldBeNull();
    [Fact] void should_read_no_acknowledgement_from_an_older_job() => _older.AllReadEventsAcknowledged.ShouldBeFalse();
    [Fact] void should_not_read_a_replaced_read_model_from_an_older_job() => _older.ReadModelReplaced.ShouldBeFalse();
    [Fact] void should_read_no_event_types_from_an_older_job() => _older.EventTypesRead.ShouldBeEmpty();
    [Fact] void should_read_no_filters_from_an_older_job() => _older.FiltersApplied.ShouldBeNull();

    JobStateWithLastHandledEvent Read(BsonDocument document)
    {
        // Encode and decode actual BSON bytes, as the Mongo job storage does.
        using var reader = new BsonDocumentReader(BsonSerializer.Deserialize<BsonDocument>(document.ToBson()));
        return (JobStateWithLastHandledEvent)_serializer.Deserialize(
            BsonDeserializationContext.CreateRoot(reader),
            new BsonDeserializationArgs { NominalType = typeof(JobStateWithLastHandledEvent) });
    }
}
