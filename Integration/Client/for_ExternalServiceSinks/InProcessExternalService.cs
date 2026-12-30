// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace Cratis.Chronicle.Integration.for_ExternalServiceSinks;

/// <summary>
/// Represents an external service a real kernel writes to over a real loopback connection, which records every call it receives.
/// </summary>
/// <param name="grpc">Whether the service speaks gRPC over HTTP/2 instead of HTTP.</param>
public sealed class InProcessExternalService(bool grpc) : IAsyncDisposable
{
    readonly ConcurrentQueue<RecordedCall> _calls = new();
    readonly ConcurrentDictionary<string, string> _state = new();
    WebApplication? _app;

    /// <summary>
    /// Gets the base URL of the service.
    /// </summary>
    public string Url { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the calls the service received, in the order they arrived.
    /// </summary>
    public IReadOnlyList<RecordedCall> Calls => [.. _calls];

    /// <summary>
    /// Gets the state the service holds, by key: the JSON body of an HTTP service, and the fields by number of a gRPC customer.
    /// </summary>
    public IReadOnlyDictionary<string, string> State => _state;

    /// <summary>
    /// Gets or sets a value indicating whether the service answers every write with a server error.
    /// </summary>
    public bool FailWrites { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the list of customers shows every name changed, so what a capture reads of the
    /// service is never what the service holds for the key, and the changes never settle.
    /// </summary>
    public bool ShowNamesChanged { get; set; }

    /// <summary>
    /// Gets or sets how many customers the paged list holds.
    /// </summary>
    public int PagedCustomers { get; set; } = 5;

    /// <summary>
    /// Gets or sets how many customers a page of the paged list holds.
    /// </summary>
    public int PageSize { get; set; } = 2;

    /// <summary>
    /// Starts the service on a free loopback port.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    public async Task Start()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => options.Listen(
            IPAddress.Loopback,
            0,
            listen => listen.Protocols = grpc ? HttpProtocols.Http2 : HttpProtocols.Http1));
        _app = builder.Build();
        if (grpc)
        {
            _app.MapPost("/customers.Customers/{method}", HandleGrpc);
        }
        else
        {
            _app.MapGet("/customers", HandleHttpList);
            _app.MapGet("/paged", HandleHttpPage);
            _app.MapGet("/customers/{key}", HandleHttpRead);
            _app.MapPut("/customers/{key}", HandleHttpUpsert);
            _app.MapPost("/customers/{key}", HandleHttpUpsert);
            _app.MapDelete("/customers/{key}", HandleHttpRemove);
        }

        await _app.StartAsync();
        Url = _app.Urls.First().Replace("[::1]", "127.0.0.1", StringComparison.Ordinal);
    }

    /// <summary>
    /// Forgets the state the service holds, as if it had lost its data. The calls it received are kept.
    /// </summary>
    public void LoseState() => _state.Clear();

    /// <summary>
    /// Waits until the service has received a number of calls to an operation.
    /// </summary>
    /// <param name="operation">The operation, the HTTP verb or the gRPC method.</param>
    /// <param name="count">The number of calls to wait for.</param>
    /// <returns>Awaitable task.</returns>
    public Task WaitForCalls(string operation, int count) =>
        ReadinessWait.Until(() => Task.FromResult(Calls.Count(_ => _.Operation == operation)), received => received >= count, TimeSpanFactory.DefaultTimeout());

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_app is null) return;
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    IResult HandleHttpList(HttpContext context)
    {
        Record("LIST", string.Empty, context, null);
        var customers = new JsonArray();
        foreach (var (key, json) in _state)
        {
            var customer = new JsonObject { ["id"] = key };
            foreach (var (name, value) in JsonNode.Parse(json)!.AsObject())
            {
                var camelCased = char.ToLowerInvariant(name[0]) + name[1..];
                customer[camelCased] = camelCased == "name" && ShowNamesChanged ? $"{value}#" : value?.DeepClone();
            }

            customers.Add(customer);
        }

        return Results.Content(customers.ToJsonString(), "application/json");
    }

    IResult HandleHttpPage(HttpContext context)
    {
        var page = int.TryParse(context.Request.Query["page"], out var requested) ? requested : 1;
        Record("PAGE", page.ToString(System.Globalization.CultureInfo.InvariantCulture), context, null);
        var items = new JsonArray();
        foreach (var number in Enumerable.Range(1, PagedCustomers).Skip((page - 1) * PageSize).Take(PageSize))
        {
            items.Add(new JsonObject { ["id"] = $"paged-{number}", ["name"] = $"Paged {number}" });
        }

        var hasMore = page * PageSize < PagedCustomers;
        var envelope = new JsonObject
        {
            ["data"] = new JsonObject { ["items"] = items },
            ["paging"] = new JsonObject { ["next"] = hasMore ? $"/paged?page={page + 1}" : null }
        };
        return Results.Content(envelope.ToJsonString(), "application/json");
    }

    IResult HandleHttpRead(string key, HttpContext context)
    {
        Record(context.Request.Method, key, context, null);
        return _state.TryGetValue(key, out var json) ? Results.Content(json, "application/json") : Results.NotFound();
    }

    async Task<IResult> HandleHttpUpsert(string key, HttpContext context)
    {
        using var reader = new StreamReader(context.Request.Body);
        var body = await reader.ReadToEndAsync();
        Record(context.Request.Method, key, context, body);
        if (FailWrites) return Results.StatusCode(500);
        _state[key] = body;
        return Results.NoContent();
    }

    IResult HandleHttpRemove(string key, HttpContext context)
    {
        Record(context.Request.Method, key, context, null);
        if (FailWrites) return Results.StatusCode(500);
        _state.TryRemove(key, out _);
        return Results.NoContent();
    }

    async Task HandleGrpc(string method, HttpContext context)
    {
        await using var memory = new MemoryStream();
        await context.Request.Body.CopyToAsync(memory);
        var message = ProtobufWire.Read(memory.ToArray()[5..]);
        var key = message[1];
        var fields = JsonSerializer.Serialize(message);
        Record(method, key, context, fields);

        context.Response.ContentType = "application/grpc";
        var status = 0;
        var response = Array.Empty<byte>();
        switch (method)
        {
            case "Put" or "Delete" when FailWrites:
                status = 13;
                break;
            case "Put":
                _state[key] = fields;
                break;
            case "Delete":
                _state.TryRemove(key, out _);
                break;
            case "Get" when _state.TryGetValue(key, out var json):
                var stored = JsonSerializer.Deserialize<Dictionary<int, string>>(json)!;
                response = ProtobufWire.Customer(key, stored.GetValueOrDefault(2, string.Empty), int.Parse(stored.GetValueOrDefault(3, "0")), stored.GetValueOrDefault(4, "0") == "1");
                break;
            case "Get":
                status = 5;
                break;
        }

        if (status == 0)
        {
            await context.Response.Body.WriteAsync(ProtobufWire.Frame(response));
        }

        context.Response.AppendTrailer("grpc-status", status.ToString());
    }

    void Record(string operation, string key, HttpContext context, string? body) =>
        _calls.Enqueue(new RecordedCall(
            operation,
            key,
            context.Request.Headers.TryGetValue("Idempotency-Key", out var idempotency) ? idempotency.ToString() : null,
            context.Request.Headers.TryGetValue("X-Correlation-Id", out var correlation) ? correlation.ToString() : null,
            body,
            context.Request.Headers.TryGetValue("Authorization", out var authorization) ? authorization.ToString() : null,
            context.Request.Headers.TryGetValue("X-Api-Key", out var apiKey) ? apiKey.ToString() : null,
            context.Request.Headers.ToDictionary(_ => _.Key, _ => _.Value.ToString(), StringComparer.OrdinalIgnoreCase)));
}
