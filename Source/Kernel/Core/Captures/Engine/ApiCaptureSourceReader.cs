// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Captures;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.ExternalServices;
using Cratis.Chronicle.Observation.Webhooks.Validation;
using Cratis.Chronicle.Storage;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Captures.Engine;

/// <summary>
/// Represents an implementation of <see cref="ICaptureSourceReader"/> for API sources -
/// polling an HTTP external service for its current items while keeping requests on that service's origin,
/// or a gRPC external service through <see cref="IGrpcCaptureSourceReader"/>.
/// </summary>
/// <param name="storage"><see cref="IStorage"/> for resolving the external service.</param>
/// <param name="httpClientFactory"><see cref="IExternalServiceHttpClientFactory"/> for creating clients for the external service.</param>
/// <param name="grpcReader"><see cref="IGrpcCaptureSourceReader"/> for reading a gRPC external service.</param>
/// <param name="options">The kernel options containing the capture response budget.</param>
[Singleton]
public class ApiCaptureSourceReader(
    IStorage storage,
    IExternalServiceHttpClientFactory httpClientFactory,
    IGrpcCaptureSourceReader grpcReader,
    IOptions<ChronicleOptions> options) : ICaptureSourceReader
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

        // With ResponseHeadersRead, HttpClient.Timeout alone no longer covers reading the body.
        using var timeout = new CancellationTokenSource(client.Timeout);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        response.EnsureSuccessStatusCode();

        var node = await ReadJson(response.Content, externalService.Name, options.Value.Captures.MaximumResponseBytes, timeout.Token);
        return node switch
        {
            JsonArray array => array.OfType<JsonObject>().ToArray(),
            JsonObject @object => [@object],
            _ => []
        };
    }

    static async Task<JsonNode?> ReadJson(HttpContent content, ExternalServiceName service, int limit, CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength > limit)
        {
            throw new CaptureResponseTooLarge(service, limit);
        }

        var stream = await content.ReadAsStreamAsync(cancellationToken);
        await using var body = new MemoryStream();
        var buffer = new byte[8192];
        var remaining = limit;
        while (true)
        {
            // Read at most one byte past the budget to distinguish an exact fit from overflow.
            var count = (int)Math.Min(buffer.Length, (long)remaining + 1);
            var read = await stream.ReadAsync(buffer.AsMemory(0, count), cancellationToken);
            if (read == 0)
            {
                break;
            }

            if (read > remaining)
            {
                throw new CaptureResponseTooLarge(service, limit);
            }

            body.Write(buffer.AsSpan(0, read));
            remaining -= read;
        }

        return await ParseBody(content, body.GetBuffer(), (int)body.Length, cancellationToken);
    }

    static async Task<JsonNode?> ParseBody(HttpContent content, byte[] bytes, int length, CancellationToken cancellationToken)
    {
        var charset = content.Headers.ContentType?.CharSet;
        var isUtf8 = charset is null || string.Equals(charset, "utf-8", StringComparison.OrdinalIgnoreCase);
        var startsWithAscii = length == 0 || bytes[0] is > 0 and < 0x80;
        if (isUtf8 && startsWithAscii)
        {
            return JsonNode.Parse(bytes.AsSpan(0, length));
        }

        // Preserve charset and BOM handling for responses that cannot be parsed directly as UTF-8.
        using var encoded = new ByteArrayContent(bytes, 0, length);
        encoded.Headers.ContentType = content.Headers.ContentType;
        return JsonNode.Parse(await encoded.ReadAsStringAsync(cancellationToken));
    }
}
