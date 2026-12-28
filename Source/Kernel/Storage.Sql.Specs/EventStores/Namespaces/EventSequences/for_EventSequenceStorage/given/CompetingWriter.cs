// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.given;

/// <summary>
/// Lets another writer store its events right before the first save of events, after the check for occupied sequence numbers.
/// </summary>
/// <param name="write">The competing write.</param>
public sealed class CompetingWriter(Func<Task> write) : SaveChangesInterceptor
{
    bool _written;

    /// <inheritdoc/>
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (!_written && eventData.Context!.ChangeTracker.Entries<EventEntry>().Any())
        {
            _written = true;
            await write();
        }

        return result;
    }
}
