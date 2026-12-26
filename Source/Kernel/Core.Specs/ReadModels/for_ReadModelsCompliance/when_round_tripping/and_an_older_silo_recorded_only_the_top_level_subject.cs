// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsCompliance.when_round_tripping;

public class and_an_older_silo_recorded_only_the_top_level_subject : Specification
{
    const string DefaultSubject = "person-1";
    const string OtherSubject = "person-2";
    const string DefaultName = "Ada Lovelace";
    const string OtherName = "Grace Hopper";

    readonly JsonSchema _schema = JsonSchema.FromJson(
        """
        {
          "type": "object",
          "properties": {
            "profile": {
              "type": "object",
              "properties": {
                "name": { "type": "string", "compliance": [{ "metadataType": "PII", "details": "" }] },
                "tick": { "type": "string", "compliance": [{ "metadataType": "PII", "details": "" }] },
                "nickname": { "type": "string" }
              }
            }
          }
        }
        """);

    InMemoryEncryptionKeyStorage _keyStorage;
    ReadModelsCompliance _compliance;
    ExpandoObject _released;
    ExpandoObject _releasedAfterErasure;

    void Establish()
    {
        _keyStorage = new InMemoryEncryptionKeyStorage();
        var encryption = new Encryption();
        var provisioner = new ManagedEncryptionKeyProvisioner(_keyStorage, encryption);
        var manager = new JsonSchemaMetadataManager(
            new KnownInstancesOf<IJsonSchemaMetadataValueHandler>(
                new PIICompliancePropertyValueHandler(provisioner, _keyStorage, encryption)),
            NullLogger<JsonSchemaMetadataManager>.Instance);
        _compliance = new ReadModelsCompliance(manager, new ExpandoObjectConverter(new TypeFormats()));
    }

    async Task Because()
    {
        // Both subjects have a key, and the older silo protected the whole object for the other subject.
        await _compliance.Apply("test-store", "test-namespace", _schema, DefaultSubject, CreateInstance([]));
        var stored = await _compliance.Apply("test-store", "test-namespace", _schema, DefaultSubject, CreateInstance(new() { ["profile"] = OtherSubject }));

        // The path keys that were there before still name the default subject for one of the values.
        ((IDictionary<string, object?>)stored)[WellKnownProperties.Subjects] = ReadModelSubjects.ToExpandoObject(new Dictionary<string, string>
        {
            ["profile"] = OtherSubject,
            ["profile/name"] = DefaultSubject,
            ["profile/tick"] = OtherSubject
        });

        _released = await _compliance.Release("test-store", "test-namespace", _schema, stored);
        await _keyStorage.RecordErasureFor("test-store", "test-namespace", DefaultSubject);
        _releasedAfterErasure = await _compliance.Release("test-store", "test-namespace", _schema, stored);
    }

    static ExpandoObject CreateInstance(Dictionary<string, string> subjects)
    {
        dynamic profile = new ExpandoObject();
        profile.name = DefaultName;
        profile.tick = OtherName;
        profile.nickname = "Ada";
        dynamic instance = new ExpandoObject();
        instance.profile = profile;
        instance.__subjects = ReadModelSubjects.ToExpandoObject(subjects);
        return instance;
    }

    [Fact] void should_release_the_value_under_the_top_level_subject() => Value(_released, "name").ShouldEqual(DefaultName);
    [Fact] void should_release_the_value_of_the_top_level_subject() => Value(_released, "tick").ShouldEqual(OtherName);
    [Fact] void should_keep_a_value_that_is_not_protected() => Value(_released, "nickname").ShouldEqual("Ada");
    [Fact] void should_release_empty_once_the_recorded_subject_is_erased() => Value(_releasedAfterErasure, "name").ShouldEqual(string.Empty);
    [Fact] void should_keep_the_value_of_the_other_subject_after_the_erasure() => Value(_releasedAfterErasure, "tick").ShouldEqual(OtherName);

    static string Value(ExpandoObject instance, string property) =>
        ((IDictionary<string, object?>)((IDictionary<string, object?>)instance)["profile"]!)[property]!.ToString()!;
}
