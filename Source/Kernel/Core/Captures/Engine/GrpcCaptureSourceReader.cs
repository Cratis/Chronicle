// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.ExternalServices;
using Cratis.DependencyInjection;
using Google.Protobuf.Reflection;
using Grpc.Core;
using Grpc.Net.Client;

namespace Cratis.Chronicle.Captures.Engine;

/// <summary>
/// Represents an implementation of <see cref="IGrpcCaptureSourceReader"/> that calls a gRPC external service's method without its
/// generated types: it asks the server's reflection for the method, calls it with an empty request, and reads each answer as JSON.
/// </summary>
/// <remarks>
/// A unary and a server-streaming method are supported. A response whose only field is a repeated message is a page of items - what
/// a service that streams its list in chunks sends - and each element is an item; any other response is one item. The call goes
/// through the same client as an HTTP external service, so its authorization, headers and target policy apply.
/// </remarks>
/// <param name="httpClientFactory"><see cref="IExternalServiceHttpClientFactory"/> for creating the client the call goes through.</param>
[Singleton]
public class GrpcCaptureSourceReader(IExternalServiceHttpClientFactory httpClientFactory) : IGrpcCaptureSourceReader
{
    static readonly TimeSpan _timeout = TimeSpan.FromSeconds(60);

    /// <inheritdoc/>
    public async Task<IEnumerable<JsonObject>> Read(EventStoreName eventStore, ExternalServiceDefinition externalService, string? route)
    {
        var target = GrpcCaptureRoute.Parse(externalService.Name.Value, route);

        using var client = await httpClientFactory.Create(externalService);
        if (client.BaseAddress?.IsAbsoluteUri != true)
        {
            throw new CaptureRouteOutsideExternalService(externalService.Name.Value);
        }

        using var scope = ExternalServiceEventStoreScope.Enter(eventStore);
        using var channel = GrpcChannel.ForAddress(client.BaseAddress, new GrpcChannelOptions { HttpClient = client, DisposeHttpClient = false });
        using var timeout = new CancellationTokenSource(_timeout);

        try
        {
            var invoker = channel.CreateCallInvoker();
            var method = externalService.Endpoint.Schema is { IsDescriptor: true } schema
                ? GrpcDescriptorSet.FindMethod(schema.FileDescriptorSet ?? [], target)
                : await GrpcServerReflection.FindMethod(invoker, target, timeout.Token);
            if (method.IsClientStreaming)
            {
                throw new GrpcCaptureSourceFailed(externalService.Name.Value, $"'{target.FullName}' streams from the client, and a capture can only read a unary or server-streaming method.");
            }

            var responses = await Call(invoker, target, method, timeout.Token);
            return [.. responses.SelectMany(response => ItemsOf(method.OutputType, ProtobufMessageDecoder.Decode(method.OutputType, response)))];
        }
        catch (RpcException ex)
        {
            throw new GrpcCaptureSourceFailed(externalService.Name.Value, $"{ex.StatusCode}: {ex.Status.Detail}", ex);
        }
        catch (InvalidOperationException ex)
        {
            throw new GrpcCaptureSourceFailed(externalService.Name.Value, ex.Message, ex);
        }
    }

    static async Task<IReadOnlyList<byte[]>> Call(CallInvoker invoker, GrpcCaptureRoute route, MethodDescriptor descriptor, CancellationToken cancellationToken)
    {
        var marshaller = Marshallers.Create(_ => _, _ => _);
        var type = descriptor.IsServerStreaming ? MethodType.ServerStreaming : MethodType.Unary;
        var method = new Method<byte[], byte[]>(type, route.Service, route.Method, marshaller, marshaller);
        var options = new CallOptions(cancellationToken: cancellationToken);

        if (!descriptor.IsServerStreaming)
        {
            using var unary = invoker.AsyncUnaryCall(method, null, options, []);
            return [await unary.ResponseAsync];
        }

        var responses = new List<byte[]>();
        using var streaming = invoker.AsyncServerStreamingCall(method, null, options, []);
        while (await streaming.ResponseStream.MoveNext(cancellationToken))
        {
            responses.Add(streaming.ResponseStream.Current);
        }

        return responses;
    }

    static JsonObject[] ItemsOf(MessageDescriptor descriptor, JsonObject response)
    {
        var fields = descriptor.Fields.InDeclarationOrder();
        if (fields.Count == 1 && fields[0].IsRepeated && !fields[0].IsMap && fields[0].FieldType == FieldType.Message)
        {
            return response[fields[0].Name] is JsonArray array ? array.OfType<JsonObject>().ToArray() : [];
        }

        return [response];
    }
}
