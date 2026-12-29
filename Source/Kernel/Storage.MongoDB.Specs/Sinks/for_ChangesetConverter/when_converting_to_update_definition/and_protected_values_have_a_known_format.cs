// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ChangesetConverter.when_converting_to_update_definition;

public class and_protected_values_have_a_known_format : Specification
{
    const string Ciphertext = "ZW5jcnlwdGVkLXZhbHVl";

    ChangesetConverter _converter;
    IChangeset<AppendedEvent, ExpandoObject> _changeset;
    BsonDocument _set;

    void Establish()
    {
        var schema = JsonSchema.FromJson("""
            {
              "type": "object",
              "definitions": {
                "BirthDate": { "type": "string", "format": "date", "compliance": [ { "metadataType": "PII", "details": "" } ] }
              },
              "properties": {
                "id": { "type": "string" },
                "date": { "type": "string", "format": "date", "compliance": [ { "metadataType": "PII", "details": "" } ] },
                "dateTimeOffset": { "type": "string", "format": "date-time-offset", "compliance": [ { "metadataType": "PII", "details": "" } ] },
                "time": { "type": "string", "format": "time", "compliance": [ { "metadataType": "PII", "details": "" } ] },
                "duration": { "type": "string", "format": "duration", "security": [ { "metadataType": "EncryptedSubject", "details": "" } ] },
                "referenced": { "$ref": "#/definitions/BirthDate" },
                "person": {
                  "type": "object",
                  "properties": {
                    "birthDate": { "type": "string", "format": "date", "compliance": [ { "metadataType": "PII", "details": "" } ] }
                  }
                },
                "unprotectedDate": { "type": "string", "format": "date" }
              }
            }
            """);
        var readModel = new ReadModelDefinition(
            "people",
            "people",
            "Person",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Reducer,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema },
            []);
        var typeFormats = new TypeFormats();
        var expandoObjectConverter = new ExpandoObjectConverter(typeFormats);
        _converter = new ChangesetConverter(
            readModel,
            new MongoDBConverter(expandoObjectConverter, typeFormats, readModel, NullLogger<MongoDBConverter>.Instance),
            Substitute.For<ISinkCollections>(),
            expandoObjectConverter);
        _changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        _changeset.Changes.Returns([
            new PropertiesChanged<ExpandoObject>(
                new ExpandoObject(),
                [
                    new PropertyDifference("date", null, Ciphertext),
                    new PropertyDifference("dateTimeOffset", null, Ciphertext),
                    new PropertyDifference("time", null, Ciphertext),
                    new PropertyDifference("duration", null, Ciphertext),
                    new PropertyDifference("referenced", null, Ciphertext),
                    new PropertyDifference("person.birthDate", null, Ciphertext),
                    new PropertyDifference("unprotectedDate", null, "1990-01-02")
                ])
        ]);
    }

    async Task Because()
    {
        var result = await _converter.ToUpdateDefinition(new Key("person-1", ArrayIndexers.NoIndexers), _changeset, 42UL);
        var update = result.UpdateDefinition.Render(new RenderArgs<BsonDocument>(BsonSerializer.LookupSerializer<BsonDocument>(), BsonSerializer.SerializerRegistry));
        _set = update.AsBsonDocument["$set"].AsBsonDocument;
    }

    [Fact] void should_keep_the_protected_date() => _set["date"].ShouldEqual(new BsonString(Ciphertext));
    [Fact] void should_keep_the_protected_date_time_offset() => _set["dateTimeOffset"].ShouldEqual(new BsonString(Ciphertext));
    [Fact] void should_keep_the_protected_time() => _set["time"].ShouldEqual(new BsonString(Ciphertext));
    [Fact] void should_keep_the_protected_duration() => _set["duration"].ShouldEqual(new BsonString(Ciphertext));
    [Fact] void should_keep_a_date_protected_by_the_definition_it_refers_to() => _set["referenced"].ShouldEqual(new BsonString(Ciphertext));
    [Fact] void should_keep_a_protected_date_inside_an_object() => _set["person.birthDate"].ShouldEqual(new BsonString(Ciphertext));
    [Fact] void should_store_an_unprotected_date_as_a_date() => _set["unprotectedDate"].BsonType.ShouldEqual(BsonType.DateTime);
}
