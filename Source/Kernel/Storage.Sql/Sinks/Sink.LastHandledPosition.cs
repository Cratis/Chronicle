// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <content>
/// The position of the last event an instance has handled.
/// </content>
public partial class Sink
{
    /// <inheritdoc/>
    public async Task<LastHandledPosition> GetLastHandledPosition(Key key)
    {
        var id = GetIdString(key);
        await using var scope = await OpenScope(_tableName);
        var entity = await scope.DbContext.Entries.AsNoTracking().FirstOrDefaultAsync(BuildIdPredicate(scope.DbContext, id));
        if (entity is null)
        {
            return LastHandledPosition.NoRow;
        }

        return ReadLastHandledSequenceNumber(scope.DbContext.Entries.Entry(entity)) is { } position
            ? LastHandledPosition.At((ulong)position)
            : LastHandledPosition.Unknown;
    }
}
