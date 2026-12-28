// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceState.when_comparing;

public class equivalent_states : Specification
{
    bool _sameProperties;
    bool _differentCase;
    bool _numberAsDecimal;
    bool _extraProperties;
    bool _missingEqualsNull;
    bool _sameMomentOtherOffset;
    bool _nested;

    void Because()
    {
        _sameProperties = ExternalServiceState.AreEquivalent(Parse("{\"Name\":\"Ada\"}"), Parse("{\"Name\":\"Ada\"}"));
        _differentCase = ExternalServiceState.AreEquivalent(Parse("{\"Name\":\"Ada\"}"), Parse("{\"name\":\"Ada\"}"));
        _numberAsDecimal = ExternalServiceState.AreEquivalent(Parse("{\"Age\":36}"), Parse("{\"age\":36.0}"));
        _extraProperties = ExternalServiceState.AreEquivalent(Parse("{\"Name\":\"Ada\"}"), Parse("{\"name\":\"Ada\",\"etag\":\"3\"}"));
        _missingEqualsNull = ExternalServiceState.AreEquivalent(Parse("{\"Name\":\"Ada\",\"Nick\":null}"), Parse("{\"name\":\"Ada\"}"));
        _sameMomentOtherOffset = ExternalServiceState.AreEquivalent(Parse("{\"At\":\"2026-01-01T12:00:00+00:00\"}"), Parse("{\"at\":\"2026-01-01T13:00:00+01:00\"}"));
        _nested = ExternalServiceState.AreEquivalent(Parse("{\"Address\":{\"City\":\"Oslo\"},\"Tags\":[\"a\",1]}"), Parse("{\"address\":{\"city\":\"Oslo\",\"zip\":\"0150\"},\"tags\":[\"a\",1]}"));
    }

    [Fact] void should_match_the_same_properties() => _sameProperties.ShouldBeTrue();
    [Fact] void should_ignore_the_case_of_names() => _differentCase.ShouldBeTrue();
    [Fact] void should_compare_numbers_by_value() => _numberAsDecimal.ShouldBeTrue();
    [Fact] void should_ignore_what_the_service_adds() => _extraProperties.ShouldBeTrue();
    [Fact] void should_treat_a_missing_property_as_null() => _missingEqualsNull.ShouldBeTrue();
    [Fact] void should_compare_moments_not_texts() => _sameMomentOtherOffset.ShouldBeTrue();
    [Fact] void should_compare_nested_values() => _nested.ShouldBeTrue();

    static JsonObject Parse(string json) => JsonNode.Parse(json)!.AsObject();
}
