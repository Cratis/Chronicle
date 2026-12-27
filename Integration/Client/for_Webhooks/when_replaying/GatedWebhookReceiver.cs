// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Integration.for_Webhooks.when_replaying;

/// <summary>
/// A webhook receiver that records what it is sent and, once closed, answers only the first event source that reaches it.
/// </summary>
public sealed class GatedWebhookReceiver : HttpMessageHandler
{
    readonly object _lock = new();
    readonly List<(EventSourceId Source, ulong SequenceNumber)> _deliveries = [];
    readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _held = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _closed;

    /// <summary>
    /// Gets the event source that was let through the closed gate.
    /// </summary>
    public EventSourceId? LetThrough { get; private set; }

    /// <summary>
    /// Forgets what was sent so far and holds the answer to every event source except the first one that arrives.
    /// </summary>
    public void Close()
    {
        lock (_lock)
        {
            _deliveries.Clear();
            _closed = true;
        }
    }

    /// <summary>
    /// Answers everything that is held and everything that arrives from now on.
    /// </summary>
    public void Open() => _gate.TrySetResult();

    /// <summary>
    /// Waits until an event source is held.
    /// </summary>
    /// <param name="timeout">How long to wait.</param>
    /// <returns>Awaitable task.</returns>
    public Task WaitTillHolding(TimeSpan timeout) => _held.Task.WaitAsync(timeout);

    /// <summary>
    /// Gets the sequence numbers sent for an event source since the gate closed, in the order they arrived.
    /// </summary>
    /// <param name="source">The event source.</param>
    /// <returns>The sequence numbers.</returns>
    public IReadOnlyList<ulong> DeliveriesFor(EventSourceId source)
    {
        lock (_lock)
        {
            return [.. _deliveries.Where(delivery => delivery.Source == source).Select(delivery => delivery.SequenceNumber)];
        }
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var payload = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
        var contexts = payload["events"]!.AsArray().Select(@event => @event!["context"]!).ToArray();
        if (Record(contexts))
        {
            _held.TrySetResult();
            await _gate.Task.WaitAsync(cancellationToken);
        }

        return new(HttpStatusCode.OK);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Open();
        }

        base.Dispose(disposing);
    }

    bool Record(JsonNode[] contexts)
    {
        lock (_lock)
        {
            var mustWait = false;
            foreach (var context in contexts)
            {
                EventSourceId source = context["eventSourceId"]!.GetValue<string>();
                _deliveries.Add((source, context["sequenceNumber"]!.GetValue<ulong>()));
                if (_closed)
                {
                    LetThrough ??= source;
                    mustWait |= LetThrough != source;
                }
            }

            return mustWait;
        }
    }
}
