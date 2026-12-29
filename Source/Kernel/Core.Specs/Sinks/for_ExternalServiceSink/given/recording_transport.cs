// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.given;

/// <summary>
/// Emulates an external service: it keeps what it is sent and records every call.
/// </summary>
public class recording_transport : IExternalServiceTransport
{
    public Dictionary<string, JsonObject> Stored { get; } = [];

    public List<(string Operation, string Key, JsonObject? State, ExternalServiceCall Call)> Calls { get; } = [];

    public Exception? Failure { get; set; }

    public IEnumerable<(string Operation, string Key, JsonObject? State, ExternalServiceCall Call)> Upserts => Calls.Where(_ => _.Operation == "PutCustomer");

    public Task<JsonObject?> Read(string operation, string key, ExternalServiceCall call, CancellationToken cancellationToken)
    {
        Calls.Add((operation, key, null, call));
        return Task.FromResult(Stored.TryGetValue(key, out var state) ? state : null);
    }

    public Task Upsert(string operation, string key, JsonObject state, ExternalServiceCall call, CancellationToken cancellationToken)
    {
        Calls.Add((operation, key, state, call));
        if (Failure is not null) throw Failure;
        Stored[key] = state;
        return Task.CompletedTask;
    }

    public Task Remove(string operation, string key, ExternalServiceCall call, CancellationToken cancellationToken)
    {
        Calls.Add((operation, key, null, call));
        if (Failure is not null) throw Failure;
        Stored.Remove(key);
        return Task.CompletedTask;
    }
}
