// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventTypes.for_EventTypeRegistrar.when_registering_a_schema_stored_in_mongodb;

public class and_an_added_property_has_decimals_in_an_object_default : given.an_event_type_stored_in_mongodb
{
    const string WithTerms = """{"type":"object","properties":{"name":{"type":"string"},"terms":{"type":"object"}}}""";
    const string Terms = """{"rates":[0.1,19.90],"label":"standard"}""";
    bool _changed;
    Exception _error;

    Task Establish() => Register(RegistrationWithDefaults(WithTerms, ("/properties/terms", Terms)));

    async Task Because() => _error = await Catch.Exception(async () => _changed = await RegisterAgain(RegistrationWithDefaults(WithTerms, ("/properties/terms", Terms))));

    [Fact] void should_accept_the_registration() => _error.ShouldBeNull();
    [Fact] void should_not_report_a_change() => _changed.ShouldBeFalse();
    [Fact] Task should_not_replace_the_schema() => ShouldNotReplaceTheSchema();
}
