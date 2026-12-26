// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsCompliance.when_round_tripping;

public class and_nested_properties_belong_to_different_subjects : Specification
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
                "tick": { "type": "string", "compliance": [{ "metadataType": "PII", "details": "" }] }
              }
            }
          }
        }
        """);

    InMemoryEncryptionKeyStorage _keyStorage;
    ReadModelsCompliance _compliance;
    ExpandoObject _encrypted;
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
        dynamic profile = new ExpandoObject();
        profile.name = DefaultName;
        profile.tick = OtherName;
        dynamic instance = new ExpandoObject();
        instance.profile = profile;

        // Path-keyed lineage (plan for #4589): the nested property is owned by the other subject, its sibling by the default one.
        instance.__subjects = ReadModelSubjects.ToExpandoObject(new Dictionary<string, string>
        {
            ["profile/tick"] = OtherSubject
        });

        _encrypted = await _compliance.Apply("test-store", "test-namespace", _schema, DefaultSubject, instance);

        await _keyStorage.DeleteFor("test-store", "test-namespace", OtherSubject);
        _releasedAfterErasure = await _compliance.Release("test-store", "test-namespace", _schema, _encrypted);
    }

    [Fact] void should_keep_the_default_subjects_nested_property_after_erasing_the_other_subject() => Value(_releasedAfterErasure, "name").ShouldEqual(DefaultName);
    [Fact] void should_erase_only_the_other_subjects_nested_property() => Value(_releasedAfterErasure, "tick").ShouldEqual(string.Empty);

    static string Value(ExpandoObject instance, string property) =>
        ((IDictionary<string, object?>)((IDictionary<string, object?>)instance)["profile"]!)[property]!.ToString()!;
}
