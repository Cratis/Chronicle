// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

/// <summary>
/// The exception that is thrown when the key resolver does not supply the parent and child keys of a stored projection future.
/// </summary>
/// <param name="futureId">The identifier of the future.</param>
public class MissingRoutingInputsForProjectionFuture(ProjectionFutureId futureId)
    : Exception($"The key resolver did not supply the parent and child keys for projection future '{futureId}'.");
