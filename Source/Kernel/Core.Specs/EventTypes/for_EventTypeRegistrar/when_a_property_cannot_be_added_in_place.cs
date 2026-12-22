// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventTypes.for_EventTypeRegistrar;

[PerFactSpecificationLifecycle]
public class when_a_property_cannot_be_added_in_place : given.additive_evolution_enabled
{
    [Theory]
    [InlineData("""{"type":"object","properties":{"name":{"type":"string"},"currency":{"type":"string"}}}""", "currency", typeof(AddedEventPropertyRequiresDefault))]
    [InlineData("""{"type":"object","required":["born"],"properties":{"name":{"type":"string"},"born":{"type":"string","format":"date-time"}}}""", "born", typeof(AddedEventPropertyRequiresDefault))]
    [InlineData("""{"type":"object","properties":{"name":{"type":"string"},"currency":{"type":"string","default":"NOK","compliance":[{"metadataType":"PII"}]}}}""", "currency", typeof(AddedProtectedEventPropertyHasDefault))]
    [InlineData("""{"type":"object","properties":{"name":{"type":"string"},"address":{"$ref":"#/$defs/address"}},"$defs":{"address":{"type":"object","required":["active"],"properties":{"city":{"type":"integer"},"active":true}}}}""", "active", typeof(AddedRequiredBooleanEventPropertyHasNoDefault))]
    public async Task should_reject_registration_with_the_offending_property(string schema, string property, Type exceptionType)
    {
        if (property == "active")
        {
            const string Existing = """{"type":"object","properties":{"name":{"type":"string"},"address":{"$ref":"#/$defs/address"}},"$defs":{"address":{"type":"object","properties":{"city":{"type":"integer"}}}}}""";
            _definition = StoredEventType("some-event", (1, Existing));
        }

        var failure = await Catch.Exception(() => Register(schema));
        failure.GetType().ShouldEqual(exceptionType);
        ((EventTypePropertyEvolutionRejected)failure).Property.ShouldEqual(property);
    }
}
