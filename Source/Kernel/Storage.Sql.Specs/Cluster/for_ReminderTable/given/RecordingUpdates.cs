// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.Cluster.for_ReminderTable.given;

public class RecordingUpdates : DbCommandInterceptor
{
    public List<int> AffectedRows { get; } = [];

    public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (command.CommandText.TrimStart().StartsWith("UPDATE ", StringComparison.OrdinalIgnoreCase))
        {
            AffectedRows.Add(result);
        }

        return base.NonQueryExecutedAsync(command, eventData, result, cancellationToken);
    }
}
