// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceState.when_comparing;

public class different_states : Specification
{
    bool _otherValue;
    bool _missingProperty;
    bool _otherNumber;
    bool _otherArrayLength;
    bool _otherNested;

    void Because()
    {
        _otherValue = ExternalServiceState.AreEquivalent(Parse("{\"Name\":\"Ada\"}"), Parse("{\"name\":\"Grace\"}"));
        _missingProperty = ExternalServiceState.AreEquivalent(Parse("{\"Name\":\"Ada\"}"), Parse("{}"));
        _otherNumber = ExternalServiceState.AreEquivalent(Parse("{\"Age\":36}"), Parse("{\"age\":37}"));
        _otherArrayLength = ExternalServiceState.AreEquivalent(Parse("{\"Tags\":[\"a\",\"b\"]}"), Parse("{\"tags\":[\"a\"]}"));
        _otherNested = ExternalServiceState.AreEquivalent(Parse("{\"Address\":{\"City\":\"Oslo\"}}"), Parse("{\"address\":{\"city\":\"Bergen\"}}"));
    }

    [Fact] void should_differ_in_a_value() => _otherValue.ShouldBeFalse();
    [Fact] void should_differ_when_a_property_is_missing() => _missingProperty.ShouldBeFalse();
    [Fact] void should_differ_in_a_number() => _otherNumber.ShouldBeFalse();
    [Fact] void should_differ_in_the_length_of_an_array() => _otherArrayLength.ShouldBeFalse();
    [Fact] void should_differ_in_a_nested_value() => _otherNested.ShouldBeFalse();

    static JsonObject Parse(string json) => JsonNode.Parse(json)!.AsObject();
}
