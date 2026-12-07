// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// The exception that is thrown when a replay table is the live container of another read model.
/// </summary>
/// <param name="replayTable">The replay table that is already owned.</param>
/// <param name="readModel">The read model being replayed.</param>
/// <param name="owner">The read model that owns the replay table.</param>
/// <param name="ownerContainer">The live container of the owner.</param>
public class ReplayTableBelongsToAnotherReadModel(string replayTable, ReadModelIdentifier readModel, ReadModelIdentifier owner, ReadModelContainerName ownerContainer)
    : Exception($"Replay table '{replayTable}' is a table of read model '{owner}' (container '{ownerContainer}'), and replaying read model '{readModel}' would delete or replace its data. Give one of them another container with UpdateDefinition before replaying.");
