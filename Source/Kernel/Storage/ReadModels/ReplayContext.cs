// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.ReadModels;

/// <summary>
/// Represents the context for a replay.
/// </summary>
/// <param name="Type">The <see cref="ReadModelType"/> of the read model being replayed.</param>
/// <param name="ContainerName">The container name of the read model being replayed (collection, table, etc.).</param>
/// <param name="RevertContainerName">The container name of the model representing what one can revert / downgrade to (collection, table, etc.).</param>
/// <param name="Started">The date and time for when the replay was started.</param>
/// <remarks>
/// The sink should replay to a temporary target, and then rename to the actual target when done. This would
/// prevent any changes to the target while replaying and keeping a system operational, at least from a read perspective.
/// Once replay is done it should keep the "old" target around by renaming it a the <see cref="RevertContainerName"/>.
/// </remarks>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Storage.ReadModels.ReplayContext")]
public record ReplayContext(
    [Id(0)] ReadModelType Type,
    [Id(1)] ReadModelContainerName ContainerName,
    [Id(2)] ReadModelContainerName RevertContainerName,
    [Id(3)] DateTimeOffset Started)
{
    /// <summary>
    /// Gets the job that established the context, or null for a context established without a replay job identity.
    /// </summary>
    [Id(4)]
    public Guid? ReplayJobId { get; init; }
}
