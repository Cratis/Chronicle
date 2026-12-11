// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Captures;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.ExternalServices;
using Cratis.Chronicle.Observation.Webhooks.Validation;
using Cratis.Chronicle.Storage;
using Cratis.DependencyInjection;

namespace Cratis.Chronicle.Captures.Engine;

/// <summary>
/// Represents an implementation of <see cref="ICaptureSourceReader"/> for API sources -
/// polling an HTTP external service for its current items while keeping requests on that service's origin,
/// or a gRPC external service through <see cref="IGrpcCaptureSourceReader"/>.
/// </summary>
/// <param name="storage"><see cref="IStorage"/> for resolving the external service.</param>
/// <param name="httpClientFactory"><see cref="IExternalServiceHttpClientFactory"/> for creating clients for the external service.</param>
/// <param name="grpcReader"><see cref="IGrpcCaptureSourceReader"/> for reading a gRPC external service.</param>
[Singleton]
public class ApiCaptureSourceReader(
    IStorage storage,
    IExternalServiceHttpClientFactory httpClientFactory,
    IGrpcCaptureSourceReader grpcReader) : ICaptureSourceReader
{
    /// <inheritdoc/>
    public SourceType Type => SourceType.Api;

    /// <inheritdoc/>
    public async Task<IEnumerable<JsonObject>> Read(EventStoreName eventStore, SourceDefinition source)
    {
        var externalServices = await storage.GetEventStore(eventStore).ExternalServices.GetAll();
        var externalService = externalServices.FirstOrDefault(service => service.Name == new ExternalServiceName(source.Api ?? string.Empty))
            ?? throw new MissingExternalServiceForCapture(source.Api ?? string.Empty);

        if (externalService.Endpoint.Type == ExternalServiceEndpointType.Grpc)
        {
            return await grpcReader.Read(eventStore, externalService, source.Route);
        }

        using var client = await httpClientFactory.Create(externalService);
        var target = CaptureRoute.Resolve(externalService.Name.Value, client.BaseAddress, source.Route);
        using var request = new HttpRequestMessage(HttpMethod.Get, target);
        request.Options.Set(WebhookRequestOptions.EventStore, eventStore);
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        var content = await response.Content.ReadAsStringAsync();
        var node = JsonNode.Parse(content);
        return node switch
        {
            JsonArray array => array.OfType<JsonObject>().ToArray(),
            JsonObject @object => [@object],
            _ => []
        };
    }
}
