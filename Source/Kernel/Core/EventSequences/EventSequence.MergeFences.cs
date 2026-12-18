// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.EventSequences;

public partial class EventSequence
{
    static readonly TimeSpan _mergeFenceLease = TimeSpan.FromMinutes(5);

    readonly Dictionary<Guid, (HashSet<EventSourceId> Sources, DateTimeOffset Expires)> _mergeFences = [];
    Guid? _mergeAppendToken;

    /// <inheritdoc/>
    public Task<IReadOnlyCollection<EventSourceId>> FenceForMerge(Guid token, IReadOnlyCollection<EventSourceId> eventSources)
    {
        var now = _timeProvider.GetUtcNow();
        DropExpiredMergeFences(now);
        var sources = eventSources.ToHashSet();
        if (_mergeFences.TryGetValue(token, out var existing))
        {
            sources.UnionWith(existing.Sources);
        }

        var held = _mergeFences.Where(fence => fence.Key != token).SelectMany(fence => fence.Value.Sources).ToHashSet();
        held.IntersectWith(sources);
        if (held.Count == 0)
        {
            KeepMergeFence(token, sources, now);
        }

        return Task.FromResult<IReadOnlyCollection<EventSourceId>>(held.ToArray());
    }

    /// <inheritdoc/>
    public async Task<IdempotentAppendManyResult> AppendMergeBatch(Guid token, IEnumerable<EventToAppend> events, IReadOnlyList<IdempotencyKey?> idempotencyKeys, CorrelationId correlationId, IEnumerable<Causation> causation, Identity causedBy, ConcurrencyScopes concurrencyScopes)
    {
        var now = _timeProvider.GetUtcNow();
        DropExpiredMergeFences(now);
        var batch = events.ToArray();
        if (!_mergeFences.TryGetValue(token, out var fence) || batch.Any(@event => !fence.Sources.Contains(@event.EventSourceId)))
        {
            return new(AppendManyResult.Failed(correlationId, [AppendError.MergeFenceLost]));
        }

        KeepMergeFence(token, fence.Sources, now);
        _mergeAppendToken = token;
        try
        {
            return await AppendManyWithIdempotencyKeys(batch, idempotencyKeys, correlationId, causation, causedBy, concurrencyScopes);
        }
        finally
        {
            _mergeAppendToken = null;
        }
    }

    /// <inheritdoc/>
    public Task ReleaseMergeFence(Guid token)
    {
        _mergeFences.Remove(token);
        return Task.CompletedTask;
    }

    bool IsFencedByMerge(EventSourceId source)
    {
        DropExpiredMergeFences(_timeProvider.GetUtcNow());
        return _mergeFences.Any(fence => fence.Key != _mergeAppendToken && fence.Value.Sources.Contains(source));
    }

    bool HasLiveMergeFence()
    {
        DropExpiredMergeFences(_timeProvider.GetUtcNow());
        return _mergeFences.Count > 0;
    }

    void KeepMergeFence(Guid token, HashSet<EventSourceId> sources, DateTimeOffset now)
    {
        _mergeFences[token] = (sources, now + _mergeFenceLease);
        DelayDeactivation(_mergeFenceLease);
    }

    void DropExpiredMergeFences(DateTimeOffset now)
    {
        if (_mergeFences.Count == 0) return;
        foreach (var (token, fence) in _mergeFences)
        {
            if (fence.Expires <= now) _mergeFences.Remove(token);
        }
    }
}
