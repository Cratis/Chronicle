// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine;

/// <summary>
/// The exception thrown when an update-only event is declared outside a supported root from handler.
/// </summary>
/// <param name="projectionId">The projection declaring the handler.</param>
public class UpdateOnlyIsOnlySupportedForRootFrom(ProjectionId projectionId)
    : Exception($"Projection '{projectionId}' can only declare update-only on a root from handler without a parent key or a join for the same event type.");
