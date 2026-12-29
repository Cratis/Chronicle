// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Reactive.Threading.Tasks;
using System.Text;
using System.Text.Json;
using Cratis.Arc.Queries;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage.Namespaces;
using Grpc.Core;
using Microsoft.AspNetCore.Routing;
using ProtoBuf.Grpc;
using ProtoBuf.Grpc.Client;
using NamespacesService = Cratis.Chronicle.Contracts.Namespaces.INamespaces;

namespace Cratis.Chronicle.Server.for_KernelHostComposition.given;

/// <summary>
/// An undeclared Kernel observable query, <see cref="NamespaceNames.ObserveNamespaces"/>, with a namespace to emit, and every route the host serves it on.
/// </summary>
public class a_kernel_observable_query : an_authenticated_kernel_pipeline_requiring_authentication_by_default
{
    protected const string ObservedNamespace = "observed-namespace";
    const string QueryId = "the-query";
    static readonly string _queryName = $"{typeof(NamespaceNames).FullName}.{nameof(NamespaceNames.ObserveNamespaces)}";
    static readonly HttpMethod _queryMethod = new("QUERY");
    static readonly string[] _keepAliveTypes = [nameof(ObservableQueryHubMessageType.Connected), nameof(ObservableQueryHubMessageType.Ping)];

    /// <summary>
    /// The routes an observable query can be subscribed to on.
    /// </summary>
    protected enum SubscriptionRoute
    {
        QueryEndpointWebSocket = 0,
        QueryEndpointSse = 1,
        QueryMethodEndpointSse = 2,
        HubWebSocket = 3,
        HubSse = 4,
        Grpc = 5
    }

    void Establish()
    {
        var namespaces = _storage.GetEventStore(EventStore).Namespaces;
        namespaces.ObserveAll().Returns(new BehaviorSubject<IEnumerable<NamespaceState>>([new(ObservedNamespace, DateTimeOffset.UnixEpoch)]));
        _storage.ClearReceivedCalls();
    }

    /// <summary>
    /// Gets the endpoint that decides whether a subscription on the route is let in.
    /// </summary>
    /// <param name="route">The route.</param>
    /// <returns>The mapped endpoint; an unmapped route throws.</returns>
    protected RouteEndpoint EndpointFor(SubscriptionRoute route) => route switch
    {
        SubscriptionRoute.QueryMethodEndpointSse => MappedEndpoint($"Query{_queryName}", _queryMethod),
        SubscriptionRoute.HubWebSocket => MappedEndpoint("ObservableQueryDemultiplexerWebSocket", HttpMethod.Get),
        SubscriptionRoute.HubSse => MappedEndpoint("ObservableQueryDemultiplexerSSESubscribe", HttpMethod.Post),
        SubscriptionRoute.Grpc => MappedGrpcEndpoint<NamespacesService>(nameof(NamespacesService.ObserveNamespaces)),
        _ => MappedEndpoint($"Execute{_queryName}", HttpMethod.Get)
    };

    /// <summary>
    /// Subscribes to the query and waits for the first answer, whether that is a refusal or data.
    /// </summary>
    /// <param name="route">The route to subscribe on.</param>
    /// <param name="token">The bearer token of the caller, or null for an anonymous caller.</param>
    /// <returns>The outcome.</returns>
    protected async Task<SubscriptionOutcome> Subscribe(SubscriptionRoute route, string? token = null)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        TakeMatchedEndpoint();
        var (answer, received) = route switch
        {
            SubscriptionRoute.QueryEndpointWebSocket => await OverQueryEndpointWebSocket(token, deadline.Token),
            SubscriptionRoute.QueryEndpointSse => await OverQueryEndpointSse(route, HttpMethod.Get, null, token, deadline.Token),
            SubscriptionRoute.QueryMethodEndpointSse => await OverQueryEndpointSse(route, _queryMethod, new { arguments = new { eventStore = EventStore } }, token, deadline.Token),
            SubscriptionRoute.HubWebSocket => await OverHubWebSocket(token, deadline.Token),
            SubscriptionRoute.HubSse => await OverHubSse(token, deadline.Token),
            _ => await OverGrpc(token, deadline.Token)
        };
        return new(answer, received, TakeMatchedEndpoint());
    }

    async Task<(string Answer, string Received)> OverQueryEndpointWebSocket(string? token, CancellationToken cancellationToken)
    {
        try
        {
            using var socket = await Connect($"{PathOf(SubscriptionRoute.QueryEndpointWebSocket)}?eventStore={EventStore}", token, cancellationToken);
            return ("Connected", await ReadAnswer(() => ReadMessage(socket, cancellationToken)));
        }
        catch (InvalidOperationException) when (LastStatus != HttpStatusCode.SwitchingProtocols)
        {
            return (LastStatus.ToString(), string.Empty);
        }
    }

    async Task<(string Answer, string Received)> OverQueryEndpointSse(SubscriptionRoute route, HttpMethod method, object? body, string? token, CancellationToken cancellationToken)
    {
        var query = body is null ? $"?eventStore={EventStore}" : string.Empty;
        using var response = await Request(method, $"{PathOf(route)}{query}", body, token, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return (response.StatusCode.ToString(), await response.Content.ReadAsStringAsync(cancellationToken));
        }

        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(cancellationToken));
        return (response.StatusCode.ToString(), await ReadAnswer(() => ReadEvent(reader, cancellationToken)));
    }

    async Task<(string Answer, string Received)> OverHubWebSocket(string? token, CancellationToken cancellationToken)
    {
        using var socket = await Connect(PathOf(SubscriptionRoute.HubWebSocket), token, cancellationToken);
        var subscribe = JsonSerializer.SerializeToUtf8Bytes(new { type = nameof(ObservableQueryHubMessageType.Subscribe), queryId = QueryId, payload = HubRequest });
        await socket.SendAsync(subscribe, System.Net.WebSockets.WebSocketMessageType.Text, true, cancellationToken);
        var received = await ReadAnswer(() => ReadMessage(socket, cancellationToken));
        return (PropertyOf(received, "type"), received);
    }

    async Task<(string Answer, string Received)> OverHubSse(string? token, CancellationToken cancellationToken)
    {
        using var stream = await Request(HttpMethod.Get, ObservableQueryDemultiplexerEndpointMapper.SseRoute, null, token, cancellationToken);
        stream.EnsureSuccessStatusCode();
        using var reader = new StreamReader(await stream.Content.ReadAsStreamAsync(cancellationToken));
        var connectionId = PropertyOf(await ReadEvent(reader, cancellationToken), "payload");
        using var response = await Request(HttpMethod.Post, PathOf(SubscriptionRoute.HubSse), new { connectionId, queryId = QueryId, request = HubRequest }, token, cancellationToken);
        return (response.StatusCode.ToString(), await ReadAnswer(() => ReadEvent(reader, cancellationToken)));
    }

    async Task<(string Answer, string Received)> OverGrpc(string? token, CancellationToken cancellationToken)
    {
        var headers = new Metadata();
        if (token is not null) headers.Add("authorization", $"Bearer {token}");
        try
        {
            var result = await _channel.CreateGrpcService<NamespacesService>()
                .ObserveNamespaces(new() { EventStore = EventStore }, new CallContext(new CallOptions(headers, cancellationToken: cancellationToken)))
                .FirstAsync()
                .ToTask(cancellationToken);
            return (nameof(StatusCode.OK), string.Join(',', result.Data.Select(_ => _.Name)));
        }
        catch (RpcException exception)
        {
            return (exception.StatusCode.ToString(), string.Empty);
        }
    }

    static object HubRequest => new { queryName = _queryName, arguments = new { eventStore = EventStore } };

    string PathOf(SubscriptionRoute route) => $"/{EndpointFor(route).RoutePattern.RawText!.TrimStart('/')}";

    Task<WebSocket> Connect(string path, string? token, CancellationToken cancellationToken)
    {
        var client = _server.CreateWebSocketClient();
        if (token is not null) client.ConfigureRequest = request => request.Headers.Authorization = $"Bearer {token}";
        return client.ConnectAsync(new Uri(_server.BaseAddress, path), cancellationToken);
    }

    async Task<HttpResponseMessage> Request(HttpMethod method, string path, object? body, string? token, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        if (method != HttpMethod.Post) request.Headers.Accept.ParseAdd("text/event-stream");
        if (body is not null) request.Content = JsonContent.Create(body);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
    }

    static async Task<string> ReadAnswer(Func<Task<string>> read)
    {
        string message;
        do
        {
            message = await read();
        }
        while (_keepAliveTypes.Contains(PropertyOf(message, "type"), StringComparer.Ordinal));

        return message;
    }

    static async Task<string> ReadMessage(WebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[4096];
        var message = new StringBuilder();
        WebSocketReceiveResult received;
        do
        {
            received = await socket.ReceiveAsync(buffer, cancellationToken);
            message.Append(Encoding.UTF8.GetString(buffer, 0, received.Count));
        }
        while (!received.EndOfMessage);

        return message.ToString();
    }

    static async Task<string> ReadEvent(StreamReader reader, CancellationToken cancellationToken)
    {
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            if (line.StartsWith("data:", StringComparison.Ordinal)) return line["data:".Length..].Trim();
        }

        return string.Empty;
    }

    static string PropertyOf(string message, string name)
    {
        if (message.Length == 0) return string.Empty;
        using var document = JsonDocument.Parse(message);
        return document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty(name, out var value) ? value.ToString() : string.Empty;
    }

    /// <summary>
    /// Represents what a subscribing caller was told.
    /// </summary>
    /// <param name="Answer">The status, or the hub's message type, that answered the subscription.</param>
    /// <param name="Received">Everything received in answer to the subscription.</param>
    /// <param name="Endpoint">The display name of the endpoint that answered.</param>
    protected sealed record SubscriptionOutcome(string Answer, string Received, string? Endpoint);
}
