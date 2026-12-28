// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels;

/// <summary>Reasons a read cannot safely be used as a decision dependency.</summary>
public enum DecisionReadRefusalReason
{
    /// <summary>The model is reduced, not projected.</summary>
    Reducer = 0,

    /// <summary>There is not exactly one projection for the model.</summary>
    AmbiguousProjection = 1,

    /// <summary>The projection observes another sequence.</summary>
    NotEventLog = 2,

    /// <summary>The projection uses a join.</summary>
    Join = 3,

    /// <summary>The projection hierarchy or the connected kernel does not support a decision read over one event source.</summary>
    Hierarchy = 4,

    /// <summary>The projection subscribes to all events.</summary>
    OpenEndedEventTypes = 5,

    /// <summary>The projection includes derived event types.</summary>
    Derivatives = 6,

    /// <summary>The projection routes using an event property.</summary>
    FromEventProperty = 7,

    /// <summary>The projection is not routed by the raw event source ID.</summary>
    NotEventSourceKeyed = 8,

    /// <summary>The key schema converts source IDs to a different type.</summary>
    KeyConversion = 9,

    /// <summary>There are no event types to guard.</summary>
    NoEventTypes = 10,

    /// <summary>An event type ID cannot be encoded by the tail query.</summary>
    UnsupportedEventTypeId = 11,

    /// <summary>The key cannot be used as a scope label or raw source filter. GUID keys require canonical lowercase D form; this assumes all GUID event source IDs were written in that form.</summary>
    InvalidKey = 12,

    /// <summary>The fold did not reach an event visible to the diagnostic probe.</summary>
    FoldIncomplete = 13,

    /// <summary>The listed kernel definition disagrees with the client definition. This diagnostic does not certify agreement with the executing projection.</summary>
    DefinitionMismatch = 14,

    /// <summary>
    /// The reader or kernel does not support event stream scoping.
    /// </summary>
    StreamScopeNotSupported = 15,

    /// <summary>
    /// The projection is keyed by stream identifier and requires a stream-scoped read.
    /// </summary>
    StreamKeyRequiresStreamScope = 16,

    /// <summary>
    /// A stream-scoped read must select one stream type rather than all stream types.
    /// </summary>
    AllStreamsNotSupported = 17,

    /// <summary>
    /// A stream-keyed projection requires an explicit stream identifier rather than the default wildcard.
    /// </summary>
    StreamKeyRequiresExplicitStreamId = 18,

    /// <summary>
    /// The immediate fold cannot honor the projection's pinned generation delivery.
    /// </summary>
    GenerationDeliveryNotSupported = 19,

    /// <summary>The reducer accepts non-infrastructure constructor dependencies.</summary>
    ReducerDependencies = 20,

    /// <summary>The reducer filters its events and no exact kernel filter pushdown is available.</summary>
    ReducerFilters = 21,

    /// <summary>The handler generation is unavailable or a revision uses another generation.</summary>
    ReducerGeneration = 22,

    /// <summary>Not every fetched handled-type event was dispatched successfully.</summary>
    ReducerDispatchIncomplete = 23,

    /// <summary>The read model declares an event stream and cannot be read by key alone.</summary>
    ReadModelRequiresStreamScope = 24,

    /// <summary>The supplied stream type or event source type differs from the read model's declaration.</summary>
    StreamScopeDoesNotMatchReadModel = 25,

    /// <summary>
    /// The kernel lists no read-model definition or no projection definition for the client's identifiers.
    /// </summary>
    DefinitionMissing = 26
}
