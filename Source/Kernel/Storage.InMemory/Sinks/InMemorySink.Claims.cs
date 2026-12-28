// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.Sinks;

/// <content>
/// Keeps claims beside the rows, under the collection lock.
/// </content>
public partial class InMemorySink
{
    readonly Dictionary<object, HashSet<string>> _claims = [];
    readonly Dictionary<object, HashSet<string>> _rewindClaims = [];

    Dictionary<object, HashSet<string>> Claims => _isReplaying ? _rewindClaims : _claims;

    /// <inheritdoc/>
    public Task<SinkClaimResult> ApplyChangesWithClaim(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode, SinkWriteClaim claim, bool immediately = false)
    {
        var token = SinkClaims.Supports(mode) && !changeset.HasBeenRemoved() && changeset.Changes.Any(change => change is not Joined and not ChildRemovedFromAll)
            ? SinkClaims.Token(claim)
            : null;
        var write = ApplyStagedChanges(key, changeset, eventSequenceNumber, mode, token, out var outcome);
        return Task.FromResult(new SinkClaimResult(write, outcome));
    }

    /// <inheritdoc/>
    public Task<bool> HasClaim(Key key, SinkWriteClaim claim)
    {
        var token = SinkClaims.Token(claim);
        lock (_collectionLock)
        {
            return Task.FromResult(Claims.TryGetValue(GetKeyValue(key), out var held) && held.Contains(token));
        }
    }

    /// <inheritdoc/>
    public Task ReleaseClaims(IReadOnlyCollection<Key> keys, IReadOnlyCollection<SinkWriteClaim> claims)
    {
        var tokens = claims.Select(SinkClaims.Token).ToArray();
        lock (_collectionLock)
        {
            foreach (var key in keys)
            {
                var value = GetKeyValue(key);
                if (Claims.TryGetValue(value, out var held))
                {
                    held.ExceptWith(tokens);
                    if (held.Count == 0)
                    {
                        Claims.Remove(value);
                    }
                }
            }
        }

        return Task.CompletedTask;
    }

    void StoreClaim(object key, string token)
    {
        if (!Claims.TryGetValue(key, out var held))
        {
            held = new HashSet<string>(StringComparer.Ordinal);
            Claims[key] = held;
        }

        held.ExceptWith(SinkClaims.Stale(string.Concat(held), token));
        held.Add(token);
    }
}
