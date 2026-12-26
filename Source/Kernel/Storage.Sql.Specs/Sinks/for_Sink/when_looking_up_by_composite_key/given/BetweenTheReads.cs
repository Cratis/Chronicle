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
    Func<Task>? _restore;
    bool _candidatesRead;
    bool _restorePending;
    bool _changing;

    public int Changes { get; private set; }

    public bool Changed => Changes > 0;

    /// <summary>
    /// Arms the change.
    /// </summary>
    /// <param name="change">Applied between reading the candidates and loading the row.</param>
    /// <param name="restore">When given, the change repeats, and this is applied before the candidates are read again.</param>
    public void Arm(Func<Task> change, Func<Task>? restore = null)
    {
        _change = change;
        _restore = restore;
    }

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        // The change and the restore read the same table, so their own commands are ignored.
        if (_change is not { } change || _changing || !command.CommandText.Contains(table, StringComparison.Ordinal))
        {
            return result;
        }

        _changing = true;
        if (command.CommandText.Contains("\"Stamp\"", StringComparison.Ordinal) || command.CommandText.Contains("[Stamp]", StringComparison.Ordinal))
        {
            if (_restorePending && _restore is { } restore)
            {
                _restorePending = false;
                await restore();
            }

            _candidatesRead = true;
        }
        else if (_candidatesRead)
        {
            _candidatesRead = false;
            await change();
            Changes++;
            _restorePending = true;
            if (_restore is null)
            {
                _change = null;
            }
        }

        _changing = false;
        return result;
    }
}
