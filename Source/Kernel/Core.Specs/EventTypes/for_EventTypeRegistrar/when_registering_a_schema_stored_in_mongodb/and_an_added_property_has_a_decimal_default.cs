// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventTypes.for_EventTypeRegistrar.when_registering_a_schema_stored_in_mongodb;

public class and_an_added_property_has_a_decimal_default : given.an_event_type_stored_in_mongodb
{
    bool _changed;
    Exception _error;

    Task Establish() => Register(RegistrationWithDefaults(WithPrice, ("/properties/price", "0.1")));

    async Task Because() => _error = await Catch.Exception(async () => _changed = await RegisterAgain(RegistrationWithDefaults(WithPrice, ("/properties/price", "0.1"))));

    [Fact] void should_accept_the_registration() => _error.ShouldBeNull();
    [Fact] void should_not_report_a_change() => _changed.ShouldBeFalse();
    [Fact] Task should_not_replace_the_schema() => ShouldNotReplaceTheSchema();
}
