// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventTypes.for_EventTypeRegistrar.when_registering_a_schema_stored_in_mongodb;

/// <summary>
/// MongoDB keeps the default as a double, so the declared value is not what comes back. The digits are gone and the comparison is not widened for it.
/// </summary>
public class and_a_decimal_default_has_more_digits_than_a_double : given.an_event_type_stored_in_mongodb
{
    const string LongDecimal = "123.456789012345678901";
    Exception _error;

    Task Establish() => Register(RegistrationWithDefaults(WithPrice, ("/properties/price", LongDecimal)));

    async Task Because() => _error = await Catch.Exception(() => RegisterAgain(RegistrationWithDefaults(WithPrice, ("/properties/price", LongDecimal))));

    [Fact] void should_reject_the_registration() => _error.ShouldBeOfExactType<EventTypeSchemaChanged>();
    [Fact] Task should_not_replace_the_schema() => ShouldNotReplaceTheSchema();
}
