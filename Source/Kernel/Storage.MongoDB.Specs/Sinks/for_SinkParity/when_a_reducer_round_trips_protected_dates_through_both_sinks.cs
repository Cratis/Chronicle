// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkParity;

/// <summary>
/// Protected dates and times are encrypted to text before they reach the sink, while the schema keeps the format of
/// the plaintext. They have to come back as they were reduced, from both sinks and with real encryption.
/// </summary>
/// <param name="fixture">The shared <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class when_a_reducer_round_trips_protected_dates_through_both_sinks(MongoDBFixture fixture) : given.a_parity_scenario(fixture)
{
    static readonly string[] _protectedProperties = ["birthDate", "consentedAt", "wakesAt", "sleeps"];

    protected override bool ReleaseBeforeComparing => true;

    protected override IReadOnlyList<Func<ExpandoObject>> States =>
    [
        () => Person(new DateOnly(1990, 1, 2), 5),
        () => Person(new DateOnly(1991, 3, 4), 6)
    ];

    protected override JsonSchema CreateSchema() =>
        JsonSchema.FromJson(
            """
            {
              "type": "object",
              "properties": {
                "id": { "type": "string" },
                "birthDate": { "type": "string", "format": "date", "compliance": [ { "metadataType": "PII", "details": "" } ] },
                "consentedAt": { "type": "string", "format": "date-time-offset", "compliance": [ { "metadataType": "PII", "details": "" } ] },
                "wakesAt": { "type": "string", "format": "time", "compliance": [ { "metadataType": "PII", "details": "" } ] },
                "sleeps": { "type": "string", "format": "duration", "compliance": [ { "metadataType": "PII", "details": "" } ] },
                "registeredOn": { "type": "string", "format": "date" }
              }
            }
            """);

    protected override IReadModelsCompliance CreateCompliance()
    {
        var keyStorage = new InMemoryEncryptionKeyStorage();
        var encryption = new Encryption();
        var provisioner = new ManagedEncryptionKeyProvisioner(keyStorage, encryption);
        return new ReadModelsCompliance(
            new JsonSchemaMetadataManager(
                new KnownInstancesOf<IJsonSchemaMetadataValueHandler>(
                    new PIICompliancePropertyValueHandler(provisioner, keyStorage, encryption)),
                NullLogger<JsonSchemaMetadataManager>.Instance),
            new Cratis.Chronicle.Json.ExpandoObjectConverter(new TypeFormats()));
    }

    [Fact] void should_have_a_result_from_both_sinks() => (InMemoryResult is not null && MongoResult is not null).ShouldBeTrue();
    [Fact] void should_round_trip_identically_across_sinks() => ParityReport.ShouldEqual(string.Empty);
    [Fact] void should_store_every_protected_value_as_ciphertext() => _protectedProperties.Where(_ => !StoredDocument![_].IsString).ShouldBeEmpty();
    [Fact] void should_store_the_unprotected_date_as_a_date() => StoredDocument!["registeredOn"].IsBsonDateTime.ShouldBeTrue();

    static ExpandoObject Person(DateOnly birthDate, int hour) =>
        Expando(
            ("id", "root-1"),
            ("birthDate", birthDate),
            ("consentedAt", new DateTimeOffset(2026, 12, 28, hour, 0, 0, TimeSpan.Zero)),
            ("wakesAt", new TimeOnly(hour, 30)),
            ("sleeps", TimeSpan.FromHours(hour)),
            ("registeredOn", new DateOnly(2026, 12, 28)));
}
