// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

/// <summary>
/// The exception that is thrown when a stored projection future does not refer to an event in the event sequence the projection reads.
/// </summary>
/// <param name="futureId">The identifier of the future.</param>
public class ProjectionFutureFromAnotherEventSequence(ProjectionFutureId futureId)
    : Exception($"Projection future '{futureId}' does not refer to an event in the event sequence the projection reads.");
