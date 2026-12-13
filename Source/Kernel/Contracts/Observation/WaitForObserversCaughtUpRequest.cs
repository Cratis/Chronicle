// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Observation;

/// <summary>
/// Represents a request to wait for observers to have caught up with the event sequence as it is at the time of the call.
/// </summary>
[ProtoContract]
public class WaitForObserversCaughtUpRequest
{
    /// <summary>
    /// Gets or sets the event store.
    /// </summary>
    [ProtoMember(1)]
    public string EventStore { get; set; }

    /// <summary>
    /// Gets or sets the namespace.
    /// </summary>
    [ProtoMember(2)]
    public string Namespace { get; set; }

    /// <summary>
    /// Gets or sets the event sequence.
    /// </summary>
    [ProtoMember(3)]
    public string EventSequenceId { get; set; }

    /// <summary>
    /// Gets or sets the identifiers of the observers to wait for. An identifier that matches no observer is reported as outstanding.
    /// </summary>
    [ProtoMember(4)]
    public IEnumerable<string> ObserverIds { get; set; } = new List<string>();

    /// <summary>
    /// Gets or sets the maximum time in milliseconds to wait on the server. Zero waits without a time limit.
    /// </summary>
    [ProtoMember(5)]
    public long TimeoutMilliseconds { get; set; }
}
