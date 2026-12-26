// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.ReadModels.for_ReadModelSubjectPath;

public class when_getting_protected_paths : Specification
{
    readonly JsonSchema _schema = JsonSchema.FromJson(
        """
        {
          "type": "object",
          "definitions": {
            "Person": {
              "type": "object",
              "properties": {
                "name": { "type": "string", "compliance": [{ "metadataType": "PII", "details": "" }] },
                "manager": { "$ref": "#/definitions/Person" }
              }
            }
          },
          "properties": {
            "profile": {
              "type": "object",
              "properties": {
                "nickname": { "type": "string" },
                "home": {
                  "type": "object",
                  "properties": {
                    "street": { "type": "string", "compliance": [{ "metadataType": "PII", "details": "" }] },
                    "country": { "type": "string" }
                  }
                },
                "pin": { "type": "string", "security": [{ "metadataType": "EncryptedSubject", "details": "" }] },
                "contacts": {
                  "type": "array",
                  "items": {
                    "type": "object",
                    "properties": { "email": { "type": "string", "compliance": [{ "metadataType": "PII", "details": "" }] } }
                  }
                }
              }
            },
            "whole": {
              "type": "object",
              "compliance": [{ "metadataType": "PII", "details": "" }],
              "properties": { "name": { "type": "string" } }
            },
            "person": { "$ref": "#/definitions/Person" }
          }
        }
        """);

    IEnumerable<string> _nested;
    IEnumerable<string> _whole;
    IEnumerable<string> _recursive;

    void Because()
    {
        _nested = ReadModelSubjectPath.GetProtectedPaths("profile", _schema.Properties["profile"]);
        _whole = ReadModelSubjectPath.GetProtectedPaths("whole", _schema.Properties["whole"]);
        _recursive = ReadModelSubjectPath.GetProtectedPaths("person", _schema.Properties["person"]);
    }

    [Fact] void should_find_each_protected_value_and_stop_at_an_array() => _nested.ShouldContainOnly("profile/home/street", "profile/pin", "profile/contacts");
    [Fact] void should_keep_a_value_that_is_protected_as_a_whole_together() => _whole.ShouldContainOnly("whole");
    [Fact] void should_stop_at_a_recursive_reference() => _recursive.ShouldContainOnly("person/name", "person/manager");
}
