// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventTypes.for_EventTypeRegistrar.when_registering_a_schema_stored_in_mongodb;

public class and_another_property_is_added : given.an_event_type_stored_in_mongodb
{
    const string WithQuantity = """{"type":"object","properties":{"name":{"type":"string"},"price":{"type":"number","default":0.1},"quantity":{"type":"integer"}}}""";
    bool _changed;
    Exception _error;

    void Establish() => Store(WithDefault);

    async Task Because() => _error = await Catch.Exception(async () => _changed = await RegisterAgain(RegistrationWithDefaults(WithQuantity, ("/properties/quantity", "1"))));

    [Fact] void should_accept_the_registration() => _error.ShouldBeNull();
    [Fact] void should_report_a_change() => _changed.ShouldBeTrue();
    [Fact] void should_store_the_added_property() => _stored.Schemas["1"]["properties"].AsBsonDocument.Contains("quantity").ShouldBeTrue();
    [Fact] void should_keep_the_recorded_default() => _stored.Schemas["1"]["properties"]["price"]["default"].AsDouble.ShouldEqual(0.1);
}
