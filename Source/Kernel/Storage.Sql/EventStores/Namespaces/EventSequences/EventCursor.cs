// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Identities;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

/// <summary>
/// Represents an implementation of <see cref="IEventCursor"/> for SQL-based event storage.
/// </summary>
/// <param name="query">The queryable source of events.</param>
/// <param name="scope">The <see cref="DbContextScope{EventSequenceDbContext}"/> that owns the query context.</param>
/// <param name="eventStore">The event store name.</param>
/// <param name="namespace">The namespace name.</param>
/// <param name="identityStorage">Identity storage for resolving identities.</param>
/// <param name="batchSize">Number of events to fetch per batch.</param>
/// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
public class EventCursor(
    IQueryable<EventEntry> query,
    DbContextScope<EventSequenceDbContext> scope,
    EventStoreName eventStore,
    EventStoreNamespaceName @namespace,
    IIdentityStorage identityStorage,
    int batchSize = 100,
    CancellationToken cancellationToken = default) : IEventCursor
{
    readonly IQueryable<EventEntry> _query = query;
    readonly DbContextScope<EventSequenceDbContext> _scope = scope;
    readonly EventStoreName _eventStore = eventStore;
    readonly EventStoreNamespaceName _namespace = @namespace;
    readonly IIdentityStorage _identityStorage = identityStorage;
    readonly CancellationToken _cancellationToken = cancellationToken;
    readonly int _batchSize = batchSize;
    readonly ulong? _startSequenceNumber;
    ulong? _lastSequenceNumber;
    bool _hasMore = true;

    /// <summary>
    /// Initializes a new instance of the <see cref="EventCursor"/> class with an optional initial lower bound.
    /// </summary>
    /// <param name="query">The queryable source of events.</param>
    /// <param name="scope">The scope that owns the query context.</param>
    /// <param name="eventStore">The event store name.</param>
    /// <param name="namespace">The namespace name.</param>
    /// <param name="identityStorage">Identity storage for resolving identities.</param>
    /// <param name="startSequenceNumber">Optional inclusive lower bound applied only to the first page.</param>
    /// <param name="batchSize">Number of events to fetch per batch.</param>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    internal EventCursor(
        IQueryable<EventEntry> query,
        DbContextScope<EventSequenceDbContext> scope,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        IIdentityStorage identityStorage,
        EventSequenceNumber? startSequenceNumber,
        int batchSize = 100,
        CancellationToken cancellationToken = default)
        : this(query, scope, eventStore, @namespace, identityStorage, batchSize, cancellationToken)
    {
        _startSequenceNumber = startSequenceNumber?.Value;
    }

    /// <inheritdoc/>
    public IEnumerable<AppendedEvent> Current { get; private set; } = [];

    /// <summary>
    /// Gets whether to load original content and revisions.
    /// </summary>
    internal bool IncludeHistory { get; init; }

    /// <summary>
    /// Gets the generation-aware content conversion supplied by storage.
    /// </summary>
    internal Func<EventEntry, IReadOnlyCollection<NamedTag>, Task<AppendedEvent>>? ConvertEntry { get; init; }

    /// <summary>Gets the recorder for events handed out by this cursor.</summary>
    internal EventReadBatchMetrics? ReadBatchMetrics { get; init; }

    /// <summary>Gets the storage operation that opened this cursor.</summary>
    internal string ReadOperation { get; init; } = EventReadBatchMetrics.Other;

    /// <inheritdoc/>
    public async Task<bool> MoveNext()
    {
        if (!_hasMore)
        {
            return false;
        }

        _cancellationToken.ThrowIfCancellationRequested();

        var batchQuery = ContinueAfterLastRead()
            .OrderBy(e => e.SequenceNumber)
            .Take(_batchSize);
        var eventEntries = await (IncludeHistory ? batchQuery : batchQuery.WithoutHistory())
            .ToListAsync(_cancellationToken);

        if (eventEntries.Count == 0)
        {
            _hasMore = false;
            Current = [];
            return false;
        }

        var namedTags = await NamedTagEntries.LoadFor(_scope.DbContext, _scope.DbContext.TableName, eventEntries.Select(entry => entry.SequenceNumber), _cancellationToken);
        var appendedEvents = new List<AppendedEvent>();
        foreach (var eventEntry in eventEntries)
        {
            var tags = NamedTagEntries.At(namedTags, eventEntry.SequenceNumber);
            appendedEvents.Add(ConvertEntry is not null
                ? await ConvertEntry(eventEntry, tags)
                : await EventEntryConverter.ToAppendedEvent(eventEntry, _eventStore, _namespace, _identityStorage, tags));
        }

        Current = appendedEvents;
        ReadBatchMetrics?.Record(ReadOperation, EventReadBatchMetrics.Sql, eventEntries.Count);
        _lastSequenceNumber = eventEntries[^1].SequenceNumber;
        _hasMore = eventEntries.Count == _batchSize;

        return true;
    }

    /// <inheritdoc/>
    public void Dispose() => _scope.Dispose();

    IQueryable<EventEntry> ContinueAfterLastRead()
    {
        if (_lastSequenceNumber is { } lastSequenceNumber)
        {
            return _query.Where(entry => entry.SequenceNumber > lastSequenceNumber);
        }

        if (_startSequenceNumber is { } startSequenceNumber)
        {
            return _query.Where(entry => entry.SequenceNumber >= startSequenceNumber);
        }

        return _query;
    }
}
