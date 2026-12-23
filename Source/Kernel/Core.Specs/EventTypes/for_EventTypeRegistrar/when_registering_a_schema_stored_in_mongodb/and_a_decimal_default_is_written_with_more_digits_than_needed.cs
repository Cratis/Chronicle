// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventTypes.for_EventTypeRegistrar.when_registering_a_schema_stored_in_mongodb;

/// <summary>
/// Earlier versions handed the default back with 17 digits, so an application could only start by declaring exactly those.
/// </summary>
public class and_a_decimal_default_is_written_with_more_digits_than_needed : given.an_event_type_stored_in_mongodb
{
    Exception _longForm;
    Exception _shortForm;

    void Establish() => Store(WithDefault);

    async Task Because()
    {
        _longForm = await Catch.Exception(() => RegisterAgain(Registration(WithDefault.Replace("0.1", "0.10000000000000001", StringComparison.Ordinal))));
        _shortForm = await Catch.Exception(() => RegisterAgain(Registration(WithDefault)));
    }

    [Fact] void should_reject_the_long_form() => _longForm.ShouldBeOfExactType<EventTypeSchemaChanged>();
    [Fact] void should_accept_the_short_form() => _shortForm.ShouldBeNull();
    [Fact] Task should_not_replace_the_schema() => ShouldNotReplaceTheSchema();
}
