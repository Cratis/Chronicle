// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.Concepts.Events.for_RedactionEventContent;

public class when_building_from_an_import_causation : Specification
{
    const string ImportId = "4f1c7a52-0d4e-4b53-9a3c-5f1d2b7e9a10";
    ExpandoObject _payload;
    string _json;

    void Because()
    {
        var causation = new Causation(
            DateTimeOffset.UtcNow,
            CausationType.Import,
            new Dictionary<string, string>
            {
                ["importId"] = ImportId,
                ["eventIndex"] = "7",
                ["chunkIndex"] = "2",
                ["other"] = "sensitive-value"
            });
        _payload = RedactionEventContent.FromOriginal(
            "reason",
            "original",
            DateTimeOffset.UtcNow,
            CorrelationId.New(),
            [causation],
            [IdentityId.NotSet]).ToPayload();
        _json = global::System.Text.Json.JsonSerializer.Serialize(_payload);
    }

    [Fact] void should_keep_the_import_id() => ((IDictionary<string, object?>)_payload)["importId"].ShouldEqual(ImportId);
    [Fact] void should_keep_the_event_index() => ((IDictionary<string, object?>)_payload)["importEventIndex"].ShouldEqual("7");
    [Fact] void should_not_keep_other_causation_properties() => _json.ShouldNotContain("sensitive-value");
    [Fact] void should_not_keep_the_chunk_index() => _json.ShouldNotContain("chunkIndex");
}
