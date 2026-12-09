// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Testing.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Testing.for_EventStoreForTesting.when_sharing_schemas;

public class and_metadata_providers_capture_store_state : Specification
{
    static readonly AsyncLocal<string?> _configuration = new();

    [Fact]
    async Task should_emit_the_compliance_metadata_for_each_store()
    {
        var artifacts = new InMemoryClientArtifactsProvider
        {
            EventTypes = [typeof(Recorded)],
            ComplianceForPropertiesProviders = [typeof(ConfiguredComplianceProvider)]
        };

        var results = await Task.WhenAll(
            Task.Run(() => GetMetadata(artifacts, "first")),
            Task.Run(() => GetMetadata(artifacts, "second")))
            .WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

        results.ShouldEqual([new ComplianceSchemaMetadata("configured", "first"), new ComplianceSchemaMetadata("configured", "second")]);
    }

    static ComplianceSchemaMetadata GetMetadata(IClientArtifactsProvider artifacts, string configuration)
    {
        _configuration.Value = configuration;
        using var services = new ServiceCollection().BuildServiceProvider();
        using var store = new EventStoreForTesting(services, artifacts);
        var schema = store.EventTypes.GetSchemaFor(store.EventTypes.GetEventTypeFor(typeof(Recorded)).Id);
        return schema.ActualProperties.Values.Single().GetComplianceMetadata().Single();
    }

    [EventType("testing-catalog-store-metadata-recorded")]
    record Recorded(string Value);

    sealed class ConfiguredComplianceProvider : ICanProvideComplianceMetadataForProperty
    {
        readonly string _details = _configuration.Value ?? "unconfigured";

        public bool CanProvide(PropertyInfo property) => property.DeclaringType == typeof(Recorded);

        public ComplianceMetadata Provide(PropertyInfo property) => new("configured", _details);
    }
}
