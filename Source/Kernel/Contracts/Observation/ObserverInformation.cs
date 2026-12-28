// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Events;

namespace Cratis.Chronicle.Contracts.Observation;

/// <summary>
/// Represents the information about an observer.
/// </summary>
[ProtoContract]
public class ObserverInformation
{
    /// <summary>
    /// Gets or sets the unique identifier of the observer.
    /// </summary>
    [ProtoMember(1)]
    public string Id { get; set; }

    /// <summary>
    /// Gets or sets the event sequence the observer is observing.
    /// </summary>
    [ProtoMember(2)]
    public string EventSequenceId { get; set; }

    /// <summary>
    /// Gets or sets the type of observer.
    /// </summary>
    [ProtoMember(3)]
    public ObserverType Type { get; set; }

    /// <summary>
    /// Gets or sets the type of observer.
    /// </summary>
    [ProtoMember(4)]
    public ObserverOwner Owner { get; set; }

    /// <summary>
    /// Gets or sets the types of events the observer is observing.
    /// </summary>
    [ProtoMember(5)]
    public IEnumerable<EventType> EventTypes { get; set; } = new List<EventType>();

    /// <summary>
    /// Gets or sets the next event sequence number the observer will observe.
    /// </summary>
    [ProtoMember(6)]
    public ulong NextEventSequenceNumber { get; set; }

    /// <summary>
    /// Gets or sets the event sequence number the observer last handled.
    /// </summary>
    [ProtoMember(7)]
    public ulong LastHandledEventSequenceNumber { get; set; }

    /// <summary>
    /// Gets or sets the tail event sequence number for the observed event sequence.
    /// </summary>
    [ProtoMember(11)]
    public ulong TailEventSequenceNumber { get; set; }

    /// <summary>
    /// Gets or sets the number of events the observer has handled, counted from the beginning of the event sequence to the last handled event sequence number.
    /// </summary>
    [ProtoMember(12)]
    public ulong HandledEventCount { get; set; }

    /// <summary>
    /// Gets or sets the running state of the observer.
    /// </summary>
    [ProtoMember(8)]
    public ObserverRunningState RunningState { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the observer is subscribed to its handler.
    /// </summary>
    [ProtoMember(9)]
    public bool IsSubscribed { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the observer supports replay scenarios.
    /// </summary>
    [ProtoMember(10, IsRequired = true)]
    [DefaultValue(true)]
    public bool IsReplayable { get; set; } = true;

    /// <summary>
    /// Gets or sets when the running state last changed to its current value; null when unknown.
    /// </summary>
    [ProtoMember(13)]
    public SerializableDateTimeOffset? RunningStateChangedAt { get; set; }

    /// <summary>
    /// Gets or sets whether a replay has been requested but has no job yet.
    /// </summary>
    [ProtoMember(14)]
    public bool IsReplayWaiting { get; set; }
}
