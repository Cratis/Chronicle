// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage;

public class when_building_redaction_content_from_an_imported_event : Specification
{
    const string ImportId = "4f1c7a52-0d4e-4b53-9a3c-5f1d2b7e9a10";
    Event _original;
    Causation _causation;
    RedactionEventContent _content;

    void Establish()
    {
        _causation = new Causation(DateTimeOffset.UtcNow, CausationType.Import, new Dictionary<string, string> { ["importId"] = ImportId, ["eventIndex"] = "7", ["chunkIndex"] = "2" });
        _original = new Event(
            1,
            CorrelationId.New(),
            [_causation],
            [IdentityId.NotSet],
            "d0b8f8a4-6d0d-4a1a-9a0a-1a2b3c4d5e6f",
            DateTimeOffset.UtcNow,
            EventSourceType.Default,
            "source",
            EventStreamType.All,
            EventStreamId.Default,
            [],
            new Dictionary<string, BsonDocument>(),
            new Dictionary<string, string>(),
            []);
    }

    void Because() => _content = EventSequenceStorage.CreateRedactionContent(_original, "contains sensitive data");

    [Fact] void should_keep_the_import_id() => _content.ImportId.ShouldEqual(ImportId);
    [Fact] void should_keep_the_event_index() => _content.ImportEventIndex.ShouldEqual("7");
    [Fact] void should_erase_the_causation_properties() => _content.Causation.Single().Properties.ShouldBeEmpty();
}
