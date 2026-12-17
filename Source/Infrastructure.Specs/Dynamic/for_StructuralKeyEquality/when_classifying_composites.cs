// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Dynamic.for_StructuralKeyEquality;

public class when_classifying_composites : Specification
{
    const string JsonText = """{"a":1}""";
    bool[] _scalarResults;
    bool[] _compositeResults;
    bool _unclassifiableResult;

    void Because()
    {
        object?[] scalars =
        [
            null,
            1,
            JsonText,
            new wrapped_id(new string_id(JsonText)),
            JsonValue.Create(JsonText),
            JsonSerializer.SerializeToElement(JsonText)
        ];
        object?[] composites =
        [
            JsonValue.Create(new { a = 1 }),
            JsonSerializer.SerializeToElement(new { a = 1 }),
            new { a = 1 }.AsExpandoObject(),
            new { a = 1 }
        ];
        _scalarResults = scalars.Select(StructuralKeyEquality.IsComposite).ToArray();
        _compositeResults = composites.Select(StructuralKeyEquality.IsComposite).ToArray();
        _unclassifiableResult = StructuralKeyEquality.IsComposite(JsonValue.Create(new { n = double.NaN }));
    }

    [Fact] void should_not_classify_scalar_materializations_as_composites() => _scalarResults.ShouldEachConformTo(result => !result);
    [Fact] void should_classify_structured_materializations_as_composites() => _compositeResults.ShouldEachConformTo(result => result);
    [Fact] void should_route_an_unclassifiable_json_value_to_structural_comparison() => _unclassifiableResult.ShouldBeTrue();

    record string_id(string Value) : ConceptAs<string>(Value);
    record wrapped_id(string_id Value) : ConceptAs<string_id>(Value);
}
