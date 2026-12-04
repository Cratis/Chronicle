// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Bson.Serialization;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverState;

public class when_reading_a_document_with_unknown_alert_fields : Specification
{
    readonly ObserverState _original = new()
    {
        Id = "observer",
        AlertLifecycleId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
        AlertRevision = 42
    };

    BsonDocument _document;
    ObserverState _read;

    void Establish() => _document = _original.ToBsonDocument()
        .Add("alertQuietLifecycleId", new BsonBinaryData(Guid.Parse("22222222-2222-2222-2222-222222222222"), GuidRepresentation.Standard))
        .Add("alertQuietRevision", new BsonInt64(4294967297L));

    void Because() => _read = BsonSerializer.Deserialize<ObserverState>(_document);

    [Fact] void should_read_the_observer_identifier() => _read.Id.ShouldEqual(_original.Id);
    [Fact] void should_keep_the_known_alert_lifecycle() => _read.AlertLifecycleId.ShouldEqual(_original.AlertLifecycleId);
    [Fact] void should_keep_the_known_alert_revision() => _read.AlertRevision.ShouldEqual(_original.AlertRevision);
}
