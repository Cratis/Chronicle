// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// The exception that is thrown when the table a replay would continue in or promote does not exist.
/// </summary>
/// <param name="table">The live read model table.</param>
/// <param name="replayTable">The replay table that does not exist.</param>
public class ReplayTableIsMissing(string table, string replayTable)
    : Exception($"The replay table '{replayTable}' for '{table}' does not exist; start the replay again.");
