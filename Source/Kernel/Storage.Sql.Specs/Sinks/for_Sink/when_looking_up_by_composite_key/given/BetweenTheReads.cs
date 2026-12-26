// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_composite_key.given;

/// <summary>
/// Changes the table after a lookup has read its candidates and before it loads the row.
/// </summary>
/// <param name="table">The table the lookup reads.</param>
public sealed class BetweenTheReads(string table) : DbCommandInterceptor
{
    Func<Task>? _change;
    bool _candidatesRead;

    public bool Changed { get; private set; }

    public void Arm(Func<Task> change) => _change = change;

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        if (_change is { } change && command.CommandText.Contains(table, StringComparison.Ordinal))
        {
            if (command.CommandText.Contains("\"Stamp\"", StringComparison.Ordinal))
            {
                _candidatesRead = true;
            }
            else if (_candidatesRead)
            {
                // Disarmed before the change, which reads the same table.
                _change = null;
                await change();
                Changed = true;
            }
        }

        return result;
    }
}
