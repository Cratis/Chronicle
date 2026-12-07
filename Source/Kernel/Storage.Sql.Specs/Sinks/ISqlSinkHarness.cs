// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// Provides isolated SQL storage shared by the sinks and inspection contexts in one specification.
/// </summary>
public interface ISqlSinkHarness : ISinkHarness
{
    /// <summary>
    /// Gets the connection string for the specification's database.
    /// </summary>
    string ConnectionString { get; }

    /// <summary>
    /// Gets the activity of the table scopes the harness has handed to sinks.
    /// </summary>
    ReadActivity Reads { get; }

    /// <summary>
    /// Gets or sets the registered definitions that sinks consult during replay transitions.
    /// </summary>
    Func<Task<IEnumerable<ReadModelDefinition>>>? RegisteredReadModels { get; set; }
}
