// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Indicates that a container name would interfere with a read model replay.
/// </summary>
public class ReadModelContainerReservedForReplay : Exception
{
    /// <summary>Initializes a refusal for a reserved container name.</summary>
    /// <param name="readModel">The read model being registered.</param>
    /// <param name="container">The requested container.</param>
    public ReadModelContainerReservedForReplay(ReadModelIdentifier readModel, ReadModelContainerName container)
        : base($"Read model '{readModel}' cannot use container '{container}': names starting with 'replay-' are reserved for the replay collections Chronicle derives from other containers. Choose another container name or naming policy.")
    {
    }

    /// <summary>Initializes a refusal for overlapping collection names.</summary>
    /// <param name="readModel">The read model being registered.</param>
    /// <param name="container">The requested container.</param>
    /// <param name="conflictingReadModel">The other read model.</param>
    /// <param name="conflictingContainer">The other read model's container.</param>
    public ReadModelContainerReservedForReplay(
        ReadModelIdentifier readModel,
        ReadModelContainerName container,
        ReadModelIdentifier conflictingReadModel,
        ReadModelContainerName conflictingContainer)
        : base($"Read model '{readModel}' cannot use container '{container}': its replay collections would share a name with read model '{conflictingReadModel}' (container '{conflictingContainer}'), and replaying either would delete or replace the other's data. Choose another container name.")
    {
    }
}
