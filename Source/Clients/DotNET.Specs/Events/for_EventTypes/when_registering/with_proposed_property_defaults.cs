// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts.Clients;
using Cratis.Chronicle.Contracts.EventTypes;
using Cratis.Chronicle.Schemas;
using Cratis.Serialization;

namespace Cratis.Chronicle.Events.for_EventTypes.when_registering;

[PerFactSpecificationLifecycle]
public class with_proposed_property_defaults : given.all_dependencies
{
    record Amount(decimal Value) : ConceptAs<decimal>(Value);
    record OrderLineAdded
    {
        public string Unit { get; init; } = "piece";
    }

    [EventType]
    record OrderPlaced(Amount? Amount = null, int? Quantity = 42)
    {
        public int Priority { get; init; }
        public int? DiscountPercentage { get; init; }
        public string Currency { get; init; } = "NOK";
        public OrderLineAdded[] Lines { get; init; } = [];
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_send_defaults_without_changing_prior_schema_text(bool precise)
    {
        ((IKernelCapabilities)_eventStore.Connection).Capabilities.Returns(precise ? [KernelCapabilities.PreciseEventTypeSchemas] : []);
        _clientArtifacts.EventTypes.Returns([typeof(OrderPlaced)]);
        var generator = new JsonSchemaGenerator(
            new ComplianceMetadataResolver(new KnownInstancesOf<ICanProvideComplianceMetadataForType>(), new KnownInstancesOf<ICanProvideComplianceMetadataForProperty>()),
            new CamelCaseNamingPolicy());
        var subject = new EventTypes(_eventStore, generator, _clientArtifacts, _eventTypeMigrators);
        await subject.Discover();
        var before = precise ? generator.Generate(typeof(OrderPlaced), subject) : generator.GenerateLegacyEventType(typeof(OrderPlaced), subject);
        RegisterEventTypesRequest request = null!;
        _ = _eventTypesService.RegisterEventTypes(Arg.Do<RegisterEventTypesRequest>(value => request = value));

        await subject.Register();

        var registration = request.Types.Single();
        var actual = registration.Generations.Single();
        actual.Schema.ShouldEqual(before.ToJson());
        registration.Schema.ShouldEqual(actual.Schema);
        actual.PropertyDefaults.ContainsKey("/properties/amount").ShouldBeFalse();
        actual.PropertyDefaults.ContainsKey("/properties/discountPercentage").ShouldBeFalse();
        actual.PropertyDefaults["/properties/quantity"].ShouldEqual("42");
        actual.PropertyDefaults["/properties/priority"].ShouldEqual("0");
        actual.PropertyDefaults["/properties/currency"].ShouldEqual("\"NOK\"");
        actual.PropertyDefaults["/properties/lines/items/properties/unit"].ShouldEqual("\"piece\"");
    }
}
