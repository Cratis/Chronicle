// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Events.Constraints;

namespace Cratis.Chronicle.Storage.InMemory.Events.Constraints;

/// <summary>
/// Keeps the constraint index rebuilds an event store owes in memory.
/// </summary>
public class ConstraintReindexObligationStorage : IConstraintReindexObligationStorage
{
    readonly Lock _lock = new();
    readonly Dictionary<ConstraintReindexObligationId, ConstraintReindexObligation> _obligations = [];

    /// <inheritdoc/>
    public Task<IReadOnlyCollection<ConstraintReindexObligation>> GetAll()
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyCollection<ConstraintReindexObligation>>([.. _obligations.Values]);
        }
    }

    /// <inheritdoc/>
    public Task Save(ConstraintReindexObligation obligation)
    {
        lock (_lock)
        {
            _obligations[obligation.Id] = obligation;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task Remove(ConstraintReindexObligationId id)
    {
        lock (_lock)
        {
            _obligations.Remove(id);
        }

        return Task.CompletedTask;
    }
}
