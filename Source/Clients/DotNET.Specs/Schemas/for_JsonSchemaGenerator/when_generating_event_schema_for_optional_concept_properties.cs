// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Schemas.for_JsonSchemaGenerator;

public class when_generating_event_schema_for_optional_concept_properties : given.a_json_schema_generator
{
    record EventWithOptionalConcept(string? PlainOptional, given.StringConcept? OptionalConcept, given.StringConcept RequiredConcept);

    IList<JsonSchemaValidationError> _omitted;
    IList<JsonSchemaValidationError> _explicitNull;

    void Because()
    {
        var schema = _generator.Generate(typeof(EventWithOptionalConcept));
        _omitted = schema.Validate("""{ "RequiredConcept": "x" }""");
        _explicitNull = schema.Validate("""{ "PlainOptional": null, "OptionalConcept": null, "RequiredConcept": "x" }""");
    }

    [Fact] void should_accept_an_omitted_optional_plain_string() => _omitted.Any(_ => _.Message.Contains("'PlainOptional'")).ShouldBeFalse();
    [Fact] void should_accept_an_omitted_optional_concept() => _omitted.Any(_ => _.Message.Contains("'OptionalConcept'")).ShouldBeFalse();
    [Fact] void should_accept_an_explicit_null_optional_concept() => _explicitNull.Count.ShouldEqual(0);
    [Fact] void should_still_reject_an_omitted_non_optional_concept() => _generator.Generate(typeof(EventWithOptionalConcept)).Validate("{}").Any(_ => _.Message.Contains("'RequiredConcept'")).ShouldBeTrue();
}
