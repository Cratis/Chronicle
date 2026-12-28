// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

/// <summary>
/// Serves a substituted futures grain's change-stamped read from its configured <see cref="IProjectionFutures.GetFuturesWithReferences"/> list,
/// presenting every read as changed.
/// </summary>
public static class ChangeStampedFutures
{
    /// <summary>
    /// Makes <see cref="IProjectionFutures.GetFuturesWithReferencesIfChanged"/> return whatever <see cref="IProjectionFutures.GetFuturesWithReferences"/> currently returns.
    /// </summary>
    /// <param name="grain">The substituted grain.</param>
    public static void ServeFuturesFromTheFullList(this IProjectionFutures grain)
    {
        var activation = Guid.NewGuid();
        long version = 0;
        grain.GetFuturesWithReferencesIfChanged(Arg.Any<ProjectionFuturesStamp?>()).Returns(async _ =>
        {
            var futures = (await grain.GetFuturesWithReferences()).ToArray();
            return new ProjectionFuturesSnapshot(new ProjectionFuturesStamp(activation, ++version), futures, futures.Length);
        });
    }
}
