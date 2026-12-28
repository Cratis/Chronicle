// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Schemas.for_JsonSchemaCompatibilityExtensions;

/// <summary>
/// Regression for https://github.com/Cratis/Chronicle/issues/7012 - the Go and TypeScript clients write a dialect
/// marker and the .NET client does not, so the second client to register a shared event type was refused.
/// </summary>
public class when_comparing_dialect_markers : Specification
{
    const string None = """{"type":"object","properties":{"at":{"type":"string","format":"date-time"},"nested":{"type":"object"}}}""";
    const string Go = """{"$schema":"http://json-schema.org/draft-07/schema#","type":"object","properties":{"at":{"type":"string","format":"date-time"},"nested":{"type":"object"}}}""";
    const string TypeScript = """{"$schema":"https://json-schema.org/draft/2020-12/schema","type":"object","properties":{"at":{"type":"string","format":"date-time"},"nested":{"type":"object"}}}""";
    const string Other = """{"$schema":"http://json-schema.org/draft-04/schema#","type":"object","properties":{"at":{"type":"string","format":"date-time"},"nested":{"type":"object"}}}""";
    const string Nested = """{"type":"object","properties":{"at":{"type":"string","format":"date-time"},"nested":{"$schema":"http://json-schema.org/draft-07/schema#","type":"object"}}}""";

    static readonly (string Stored, string Incoming)[] _clientPairs = [(None, Go), (Go, None), (None, TypeScript), (TypeScript, None), (Go, Go), (TypeScript, TypeScript)];
    static readonly (string Stored, string Incoming)[] _otherPairs = [(Go, TypeScript), (TypeScript, Go), (None, Other), (Other, None), (Go, Other), (Other, Go), (None, Nested), (Nested, None)];

    bool[] _compatibleClients;
    bool[] _equalClients;
    bool[] _compatibleOthers;
    bool[] _equalOthers;

    void Because()
    {
        _compatibleClients = [.. _clientPairs.Select(IsCompatible)];
        _equalClients = [.. _clientPairs.Select(IsEqual)];
        _compatibleOthers = [.. _otherPairs.Select(IsCompatible)];
        _equalOthers = [.. _otherPairs.Select(IsEqual)];
    }

    [Fact] void should_tolerate_a_client_marker_the_other_schema_lacks() => _compatibleClients.ShouldEqual([true, true, true, true, true, true]);
    [Fact] void should_ignore_a_client_marker_the_other_schema_lacks_for_storage_equality() => _equalClients.ShouldEqual([true, true, true, true, true, true]);
    [Fact] void should_reject_different_or_unknown_dialects_and_nested_markers() => _compatibleOthers.ShouldEqual(new bool[_otherPairs.Length]);
    [Fact] void should_not_hide_different_or_unknown_dialects_and_nested_markers_from_storage() => _equalOthers.ShouldEqual(new bool[_otherPairs.Length]);

    static bool IsCompatible((string Stored, string Incoming) pair) => JsonSchema.FromJson(pair.Stored).IsCompatibleWith(JsonSchema.FromJson(pair.Incoming));
    static bool IsEqual((string Stored, string Incoming) pair) => JsonSchemaCompatibilityExtensions.EqualsIgnoringAnnotations(pair.Stored, pair.Incoming);
}
