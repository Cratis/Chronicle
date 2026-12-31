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

    /// <summary>
    /// Gets or sets a log shared by several transports, to tell in which order they were called.
    /// </summary>
    public List<string>? Log { get; set; }

    public string Name { get; set; } = string.Empty;

    public List<(string Operation, string Key, JsonObject? State, ExternalServiceCall Call)> Calls { get; } = [];

    /// <summary>
    /// Gets the state the sink read back, as it was passed along with each write.
    /// </summary>
    public List<JsonObject?> ReadBackWithWrites { get; } = [];

    public Exception? Failure { get; set; }

    public IEnumerable<(string Operation, string Key, JsonObject? State, ExternalServiceCall Call)> Upserts => Calls.Where(_ => _.Operation == "PutCustomer");

    public Task<JsonObject?> Read(string operation, ExternalServiceKey key, ExternalServiceCall call, CancellationToken cancellationToken)
    {
        Calls.Add((operation, key.Text, null, call));
        Log?.Add($"{Name}:{operation}");
        return Task.FromResult(Stored.TryGetValue(key.Text, out var state) ? state : null);
    }

    public Task Upsert(string operation, ExternalServiceKey key, JsonObject state, ExternalServiceCall call, CancellationToken cancellationToken, JsonObject? current = null)
    {
        Calls.Add((operation, key.Text, state, call));
        ReadBackWithWrites.Add(current);
        Log?.Add($"{Name}:{operation}");
        if (Failure is not null) throw Failure;
        Stored[key.Text] = state;
        return Task.CompletedTask;
    }

    public Task Remove(string operation, ExternalServiceKey key, ExternalServiceCall call, CancellationToken cancellationToken)
    {
        Calls.Add((operation, key.Text, null, call));
        Log?.Add($"{Name}:{operation}");
        if (Failure is not null) throw Failure;
        Stored.Remove(key.Text);
        return Task.CompletedTask;
    }
}
