// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Captures the named-tag hydration read rather than the cursor's primary read.</summary>
internal sealed class NamedTagCapture : DbCommandInterceptor
{
    /// <summary>Gets the named-tag read recorder.</summary>
    internal QueryCapture Capture { get; } = new();

    /// <inheritdoc/>
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        if (SqlPlanQueries.TableOf(command.CommandText) == EventSequenceMigrator.NamedTagsTable) Capture.Record(command);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }
}
