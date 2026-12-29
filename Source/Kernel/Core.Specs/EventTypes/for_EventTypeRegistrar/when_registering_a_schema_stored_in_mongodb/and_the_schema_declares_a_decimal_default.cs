// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventTypes.for_EventTypeRegistrar.when_registering_a_schema_stored_in_mongodb;

public class and_the_schema_declares_a_decimal_default : given.an_event_type_stored_in_mongodb
{
    bool _changed;
    Exception _error;

    void Establish() => Store(WithDefault);

    async Task Because() => _error = await Catch.Exception(async () => _changed = await RegisterAgain(Registration(WithDefault)));

    [Fact] void should_accept_the_registration() => _error.ShouldBeNull();
    [Fact] void should_not_report_a_change() => _changed.ShouldBeFalse();
    [Fact] Task should_not_replace_the_schema() => ShouldNotReplaceTheSchema();
}
