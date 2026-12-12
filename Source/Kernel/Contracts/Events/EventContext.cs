// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Auditing;
using Cratis.Chronicle.Contracts.Identities;

namespace Cratis.Chronicle.Contracts.Events;

/// <summary>
/// Represents the context in which an event exists - typically what it was appended with.
/// </summary>
[ProtoContract]
public class EventContext
{
    /// <summary>
    /// Gets or sets the event type.
    /// </summary>
    [ProtoMember(1)]
    public EventType EventType { get; set; }

    /// <summary>
    /// Gets or sets the event source type.
    /// </summary>
    [ProtoMember(2)]
    public string EventSourceType { get; set; }

    /// <summary>
    /// Gets or sets the event source id.
    /// </summary>
    [ProtoMember(3)]
    public string EventSourceId { get; set; }

    /// <summary>
    /// Gets or sets the sequence number of the event as persisted in the event sequence.
    /// </summary>
    [ProtoMember(4)]
    public ulong SequenceNumber { get; set; }

    /// <summary>
    /// Gets or sets the event stream type.
    /// </summary>
    [ProtoMember(5)]
    public string EventStreamType { get; set; }

    /// <summary>
    /// Gets or sets the event stream id.
    /// </summary>
    [ProtoMember(6)]
    public string EventStreamId { get; set; }

    /// <summary>
    /// Gets or sets when it occurred.
    /// </summary>
    [ProtoMember(7)]
    public SerializableDateTimeOffset Occurred { get; set; }

    /// <summary>
    /// Gets or sets the event store the event belongs to.
    /// </summary>
    [ProtoMember(8)]
    public string EventStore { get; set; }

    /// <summary>
    /// Gets or sets the namespace id the event belongs to.
    /// </summary>
    [ProtoMember(9)]
    public string Namespace { get; set; }

    /// <summary>
    /// Gets or sets the correlation id for the event.
    /// </summary>
    [ProtoMember(10)]
    public Guid CorrelationId { get; set; }

    /// <summary>
    /// Gets or sets a collection of causation for what caused the event.
    /// </summary>
    [ProtoMember(11)]
    public IList<Causation> Causation { get; set; } = [];

    /// <summary>
    /// Gets or sets a collection of Identities that caused the event.
    /// </summary>
    [ProtoMember(12)]
    public Identity CausedBy { get; set; }

    /// <summary>
    /// Gets or sets the state relevant for the observer observing.
    /// </summary>
    [ProtoMember(13)]
    public EventObservationState ObservationState { get; set; }

    /// <summary>
    /// Gets or sets the tags associated with the event.
    /// </summary>
    [ProtoMember(14, IsRequired = true)]
    public IEnumerable<string> Tags { get; set; } = new List<string>();

    /// <summary>
    /// Gets or sets the hash of the event content.
    /// </summary>
    [ProtoMember(15)]
    public string Hash { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the subject the event is about - the compliance identity.
    /// </summary>
    /// <remarks>
    /// An empty value means the sender does not carry a subject on the wire; the receiver then falls back
    /// to <see cref="EventSourceId"/>, which is the value an older server would have implied.
    /// </remarks>
    [ProtoMember(16)]
    public string Subject { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the structured named tags associated with this event.
    /// </summary>
    [ProtoMember(17)]
    public IList<NamedTag> NamedTags { get; set; } = new List<NamedTag>();

    /// <summary>
    /// Gets or sets the name of the registered event source definition the event was appended through. Empty when it was not.
    /// </summary>
    [ProtoMember(18)]
    public string EventSource { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the appended generation, or zero when unknown.
    /// </summary>
    [ProtoMember(19)]
    public uint AppendedGeneration { get; set; }

    /// <summary>
    /// Gets or sets the sequence number of the event this event compensates for, or null when it is not a compensation.
    /// </summary>
    [ProtoMember(20)]
    public ulong? CompensationFor { get; set; }

    /// <summary>
    /// Gets or sets the rehearsal the event belongs to, or empty for production.
    /// </summary>
    [ProtoMember(21)]
    public string Rehearsal { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the branch the event belongs to, or null when it is not in a branch.
    /// </summary>
    [ProtoMember(22)]
    public BranchReference? Branch { get; set; }
}
