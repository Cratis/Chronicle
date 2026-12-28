// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Captures.Engine;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.ExternalServices;
using Cratis.Chronicle.Storage;
using Cratis.DependencyInjection;

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// Represents an implementation of <see cref="IExternalServiceTransports"/>.
/// </summary>
/// <param name="storage">The <see cref="IStorage"/> holding the registered external services.</param>
/// <param name="httpClientFactory">The <see cref="IExternalServiceHttpClientFactory"/> creating clients that apply the destination policy.</param>
[Singleton]
public class ExternalServiceTransports(IStorage storage, IExternalServiceHttpClientFactory httpClientFactory) : IExternalServiceTransports
{
    /// <inheritdoc/>
    public async Task<ExternalServiceDefinition> Find(EventStoreName eventStore, ExternalServiceName name)
    {
        var services = await storage.GetEventStore(eventStore).ExternalServices.GetAll();
        return services.FirstOrDefault(service => service.Name == name) ?? throw new MissingExternalServiceForCapture(name.Value);
    }

    /// <inheritdoc/>
    public IExternalServiceTransport Create(EventStoreName eventStore, ExternalServiceDefinition definition) =>
        definition.Endpoint.Type switch
        {
            ExternalServiceEndpointType.Http => new HttpExternalServiceTransport(definition, httpClientFactory),
            ExternalServiceEndpointType.Grpc => new GrpcExternalServiceTransport(definition, httpClientFactory),
            _ => throw new ExternalServiceOperationMissing(definition.Name.Value, string.Empty, "only HTTP and gRPC external services can be written to.")
        };
}
