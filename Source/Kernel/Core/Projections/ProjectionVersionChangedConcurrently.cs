// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// The exception that is thrown when the stored projection version no longer matches a registration's expected version.
/// </summary>
/// <param name="id">The projection identifier.</param>
[GenerateSerializer]
public class ProjectionVersionChangedConcurrently(ProjectionId id)
    : Exception($"Version of projection '{id}' changed concurrently or the definition was removed. Retry the registration.");
