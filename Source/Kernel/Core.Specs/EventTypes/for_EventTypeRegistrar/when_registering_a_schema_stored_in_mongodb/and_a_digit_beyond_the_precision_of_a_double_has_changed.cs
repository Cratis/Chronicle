// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventTypes.for_EventTypeRegistrar.when_registering_a_schema_stored_in_mongodb;

public class and_a_digit_beyond_the_precision_of_a_double_has_changed : given.an_event_type_stored_in_mongodb
{
    Exception _error;

    Task Establish() => Register(RegistrationWithDefaults(WithPrice, ("/properties/price", "123.456789012345678901")));

    async Task Because() => _error = await Catch.Exception(() => RegisterAgain(RegistrationWithDefaults(WithPrice, ("/properties/price", "123.456789012345678902"))));

    [Fact] void should_reject_the_registration() => _error.ShouldBeOfExactType<EventTypeSchemaChanged>();
    [Fact] Task should_not_replace_the_schema() => ShouldNotReplaceTheSchema();
}
