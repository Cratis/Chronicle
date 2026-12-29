// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Captures.Engine;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.ExternalServices;
using Google.Protobuf.Reflection;
using Grpc.Core;
using Grpc.Net.Client;

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// Represents an <see cref="IExternalServiceTransport"/> for a gRPC external service. Only unary methods are supported.
/// </summary>
/// <param name="service">The <see cref="ExternalServiceDefinition"/>.</param>
/// <param name="httpClientFactory">The <see cref="IExternalServiceHttpClientFactory"/>.</param>
public class GrpcExternalServiceTransport(ExternalServiceDefinition service, IExternalServiceHttpClientFactory httpClientFactory) : IExternalServiceTransport
{
    static readonly TimeSpan _timeout = TimeSpan.FromSeconds(60);

    /// <inheritdoc/>
    public async Task<JsonObject?> Read(string operation, ExternalServiceKey key, ExternalServiceCall call, CancellationToken cancellationToken)
    {
        var definition = Operation(operation);
        var request = new JsonObject();
        if (definition.KeyField.Length > 0) request[definition.KeyField] = key.Text;

        try
        {
            var response = await Invoke(operation, definition, request, call, cancellationToken);
            if (response is null) return null;
            if (definition.BodyField.Length > 0)
            {
                return response[definition.BodyField] as JsonObject;
            }

            return response;
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    public async Task Upsert(string operation, ExternalServiceKey key, JsonObject state, ExternalServiceCall call, CancellationToken cancellationToken, JsonObject? current = null)
    {
        var definition = Operation(operation);
        JsonObject request;
        if (definition.BodyField.Length == 0)
        {
            request = (JsonObject)state.DeepClone();
            if (definition.KeyField.Length > 0) request[definition.KeyField] = key.Text;
        }
        else
        {
            request = new JsonObject { [definition.BodyField] = state.DeepClone() };
            if (definition.KeyField.Length > 0) request[definition.KeyField] = key.Text;
        }

        await Invoke(operation, definition, request, call, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task Remove(string operation, ExternalServiceKey key, ExternalServiceCall call, CancellationToken cancellationToken)
    {
        var definition = Operation(operation);
        var request = new JsonObject();
        if (definition.KeyField.Length > 0) request[definition.KeyField] = key.Text;

        try
        {
            await Invoke(operation, definition, request, call, cancellationToken);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            // Removing what is already gone is what the caller wanted.
        }
    }

    static async Task<byte[]> Call(CallInvoker invoker, GrpcCaptureRoute route, MethodDescriptor descriptor, JsonObject request, ExternalServiceCall call, CancellationToken cancellationToken)
    {
        var marshaller = Marshallers.Create(_ => _, _ => _);
        var method = new Method<byte[], byte[]>(MethodType.Unary, route.Service, route.Method, marshaller, marshaller);
        var metadata = new Metadata
        {
            { ExternalServiceCall.IdempotencyHeader.ToLowerInvariant(), call.IdempotencyKey },
            { ExternalServiceCall.CorrelationHeader.ToLowerInvariant(), call.CorrelationId }
        };
        var options = new CallOptions(metadata, cancellationToken: cancellationToken);
        var bytes = ProtobufMessageEncoder.Encode(descriptor.InputType, request);
        using var unary = invoker.AsyncUnaryCall(method, null, options, bytes);
        return await unary.ResponseAsync;
    }

    async Task<JsonObject?> Invoke(string name, ExternalServiceOperation operation, JsonObject request, ExternalServiceCall call, CancellationToken cancellationToken)
    {
        var target = GrpcCaptureRoute.Parse(service.Name.Value, operation.Method);

        using var client = await httpClientFactory.Create(service);
        if (client.BaseAddress?.IsAbsoluteUri != true)
        {
            throw new CaptureRouteOutsideExternalService(service.Name.Value);
        }

        using var scope = ExternalServiceEventStoreScope.Enter(call.EventStore);
        using var channel = GrpcChannel.ForAddress(client.BaseAddress, new GrpcChannelOptions { HttpClient = client, DisposeHttpClient = false });
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);

        try
        {
            var invoker = channel.CreateCallInvoker();
            var method = service.Endpoint.Schema is { IsDescriptor: true } schema
                ? GrpcDescriptorSet.FindMethod(schema.FileDescriptorSet ?? [], target)
                : await GrpcServerReflection.FindMethod(invoker, target, timeout.Token);
            if (method.IsClientStreaming || method.IsServerStreaming)
            {
                throw new ExternalServiceCallFailed(service.Name.Value, name, $"'{target.FullName}' streams, and only unary methods can be used by a sink.");
            }

            var response = await Call(invoker, target, method, request, call, timeout.Token);
            return ProtobufMessageDecoder.Decode(method.OutputType, response);
        }
        catch (RpcException ex) when (ex.StatusCode != StatusCode.NotFound)
        {
            throw new ExternalServiceCallFailed(service.Name.Value, name, $"{ex.StatusCode}: {ex.Status.Detail}", ex);
        }
        catch (InvalidOperationException ex)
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
}
