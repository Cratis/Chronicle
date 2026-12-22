// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Configuration;

/// <summary>
/// Represents the events configuration.
/// </summary>
public class Events
{
    /// <summary>
    /// Gets the number of events an unpaged query reply can contain before triggering a large-read warning.
    /// </summary>
    /// <remarks>Zero disables this threshold.</remarks>
    public int LargeReadWarningEvents { get; init; } = 10_000;

    /// <summary>
    /// Gets the number of primary-content UTF-16 code units an unpaged query reply can contain before triggering a large-read warning.
    /// </summary>
    /// <remarks>
    /// Counts characters in the primary content strings, not encoded bytes. For non-ASCII content the count can
    /// be up to three times smaller than the UTF-8 byte count. Zero disables this threshold.
    /// </remarks>
    public int LargeReadWarningContentCharacters { get; init; } = 16_777_216;

    /// <summary>
    /// Gets the estimated stored-content byte budget for a converted MongoDB event read batch.
    /// </summary>
    /// <remarks>
    /// The budget includes all stored generations and revisions. It does not limit the driver batch or heap usage.
    /// An event over the budget is delivered alone. Zero or less disables byte splitting. Changes require a restart.
    /// </remarks>
    public long MaxBytesPerReadBatch { get; init; }

    /// <summary>
    /// Number of appended event queues to use.
    /// </summary>
    /// <remarks>
    /// Each queue runs a dedicated async processing loop. Higher values allow
    /// more observer parallelism but consume more memory and idle CPU overhead.
    /// 2 queues is sufficient for most installations; increase for high-throughput
    /// scenarios with many concurrent observers.
    /// </remarks>
    public int Queues { get; init; } = 2;

    /// <summary>
    /// Bounded capacity of each appended-events queue channel.
    /// </summary>
    /// <remarks>
    /// When the channel is full the batch is not queued: the queue's subscribed observers are spilled to their
    /// catch-up path, which re-reads the missed range from each observer's persisted cursor. Appends therefore
    /// never wait for observers to drain. A smaller value spills sooner, trading live delivery for catch-up;
    /// a larger one absorbs longer bursts at the cost of memory. A value of 0 means unbounded, which never
    /// spills. Defaults to 2000 batches.
    /// </remarks>
    public int QueueBoundedCapacity { get; init; } = 2000;

    /// <summary>
    /// The most events an observer may have waiting in an appended-events queue before it is spilled to catch-up.
    /// </summary>
    /// <remarks>
    /// <see cref="QueueBoundedCapacity"/> counts batches, and a batch can hold any number of events, so on its own it
    /// does not bound memory: an observer that is slower than the appends - a reducer folding every batch into a
    /// growing state - lets the queue hold the whole burst in memory, every event with its content and context. An
    /// observer that lags by more than this many events is spilled to its catch-up path instead, which re-reads
    /// the range from storage a page at a time. A value of 0 means unbounded. Defaults to 5000 events.
    /// </remarks>
    public int QueueBoundedEvents { get; init; } = 5000;

    /// <summary>
    /// Number of appends after which an event sequence persists its state as a warm-start snapshot.
    /// </summary>
    /// <remarks>
    /// Event sequence state (the next sequence number and the per-event-type tails) is authoritative in the
    /// event tail and is rebuilt from it on activation, so it no longer needs to be written on every append.
    /// It is instead flushed on the first append after activation, every this many appends after that and on
    /// deactivation, to let a subsequent activation skip re-deriving the per-event-type tails. The first write is what
    /// lists the sequence among its namespace's sequences. Sequence numbering never depends on it: a crash between
    /// flushes loses no sequence-number correctness. Defaults to 1000 appends.
    /// </remarks>
    public int StatePersistenceInterval { get; init; } = 1000;

    /// <summary>
    /// Gets how often an active event sequence checks whether the event store's constraints have changed.
    /// </summary>
    /// <remarks>
    /// The <c language="csharp">ConstraintsChanged</c> broadcast never reaches sequence grains, so a sequence instead polls the
    /// constraints grain for a content-derived version stamp and re-reads its validators when the stamp moves.
    /// That grain is a single activation per event store, so polling it on every append would put one
    /// cluster-wide, single-threaded grain turn — a cross-silo call for every sequence not co-located with it —
    /// in front of every append, capping append throughput at that one grain's turn rate. Checking at most this
    /// often keeps the poll off the hot path, and bounds how long a constraint registered after a sequence
    /// activated can go unenforced by that sequence. A value of <see cref="TimeSpan.Zero"/> checks on every
    /// append. Defaults to 1 second.
    /// </remarks>
    public TimeSpan ConstraintsVersionCheckInterval { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Controls whether causation property values are retained in newly persisted events.
    /// Defaults to <see cref="Configuration.CausationPropertyRetention.Retain"/>.
    /// </summary>
    public CausationPropertyRetention CausationPropertyRetention { get; init; } = CausationPropertyRetention.Retain;

    /// <summary>
    /// Timeout in milliseconds for the final wait on the appended-events queue to become empty when awaiting depletion.
    /// </summary>
    /// <remarks>
    /// Bounds the wait for the queue-empty signal so awaiting depletion cannot hang indefinitely
    /// when running outside a debugger.
    /// </remarks>
    public int QueueDepletionWaitTimeoutMilliseconds { get; init; } = 500;
}
