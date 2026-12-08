// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// The exception that is thrown when the pipeline tries to use a table after its replay was refused.
/// </summary>
/// <param name="table">The live read model table.</param>
public class ReplayNotAdmitted(string table)
    : Exception($"Replay table ownership was not established for '{table}'; leave or begin the replay again.");
