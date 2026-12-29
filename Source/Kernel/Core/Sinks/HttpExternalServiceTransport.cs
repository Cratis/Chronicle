// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Captures.Engine;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.ExternalServices;
using Cratis.Chronicle.Observation.Webhooks.Validation;

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// Represents an <see cref="IExternalServiceTransport"/> for an HTTP external service.
/// </summary>
/// <param name="service">The <see cref="ExternalServiceDefinition"/>.</param>
/// <param name="httpClientFactory">The <see cref="IExternalServiceHttpClientFactory"/>.</param>
public class HttpExternalServiceTransport(ExternalServiceDefinition service, IExternalServiceHttpClientFactory httpClientFactory) : IExternalServiceTransport
{
    /// <inheritdoc/>
    public async Task<JsonObject?> Read(string operation, ExternalServiceKey key, ExternalServiceCall call, CancellationToken cancellationToken)
    {
        using var response = await Send(operation, key, null, null, call, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        EnsureSuccess(operation, response);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(body)) return null;

        var parsed = JsonNode.Parse(body);
        var definition = Operation(operation);
        if (parsed is not (JsonObject or JsonArray))
        {
            throw new ExternalServiceCallFailed(service.Name.Value, operation, "the response was not a JSON object.");
        }

        return ExternalServiceRequestShape.Select(parsed, definition, key, service.Name.Value, operation);
    }

    /// <inheritdoc/>
    public async Task Upsert(string operation, ExternalServiceKey key, JsonObject state, ExternalServiceCall call, CancellationToken cancellationToken, JsonObject? current = null)
    {
        using var response = await Send(operation, key, state, current, call, cancellationToken);
        EnsureSuccess(operation, response);
    }

    /// <inheritdoc/>
    public async Task Remove(string operation, ExternalServiceKey key, ExternalServiceCall call, CancellationToken cancellationToken)
    {
        using var response = await Send(operation, key, null, null, call, cancellationToken);

        // Removing what is already gone is what the caller wanted.
        if (response.StatusCode == HttpStatusCode.NotFound) return;
        EnsureSuccess(operation, response);
    }

    static string ContentTypeOf(ExternalServiceOperation operation) => operation.Body switch
    {
        ExternalServiceOperationBody.Patch => "application/json-patch+json",
        ExternalServiceOperationBody.MergePatch => "application/merge-patch+json",
        _ => "application/json"
    };

    static HttpMethod MethodOf(ExternalServiceOperation operation) => new(operation.Method.Trim().ToUpperInvariant());

    async Task<HttpResponseMessage> Send(string name, ExternalServiceKey key, JsonObject? state, JsonObject? current, ExternalServiceCall call, CancellationToken cancellationToken)
    {
        var operation = Operation(name);
        using var client = await httpClientFactory.Create(service);
        var route = ExternalServiceRequestShape.ResolveRoute(operation.Route, key, state, service.Name.Value, name);
        var target = CaptureRoute.Resolve(service.Name.Value, client.BaseAddress, route);
        using var request = new HttpRequestMessage(MethodOf(operation), target);
        request.Options.Set(WebhookRequestOptions.EventStore, call.EventStore);

        foreach (var (header, value) in operation.OperationHeaders)
        {
            request.Headers.TryAddWithoutValidation(header, value);
        }

        request.Headers.Remove(ExternalServiceCall.IdempotencyHeader);
        request.Headers.Remove(ExternalServiceCall.CorrelationHeader);
        request.Headers.TryAddWithoutValidation(ExternalServiceCall.IdempotencyHeader, call.IdempotencyKey);
        request.Headers.TryAddWithoutValidation(ExternalServiceCall.CorrelationHeader, call.CorrelationId);

        if (state is not null && ExternalServiceRequestShape.Body(operation, state, current, service.Name.Value, name) is { } body)
        {
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, ContentTypeOf(operation));
        }

        // The client timeout does not cover reading the body once the headers are read, so the whole call is bounded here.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(client.Timeout);
        try
        {
            return await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, timeout.Token);
        }
        catch (HttpRequestException ex)
        {
            throw new ExternalServiceCallFailed(service.Name.Value, name, ex.Message, ex);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ExternalServiceCallFailed(service.Name.Value, name, "the call timed out.", ex);
        }
    }

    ExternalServiceOperation Operation(string name) =>
        service.Endpoint.Writes?.Operations.TryGetValue(name, out var operation) == true
            ? operation
            : throw new ExternalServiceOperationMissing(service.Name.Value, name, "the service has no such operation.");

    void EnsureSuccess(string operation, HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;
        throw new ExternalServiceCallFailed(service.Name.Value, operation, $"{(int)response.StatusCode} {response.ReasonPhrase}");
    }
}
