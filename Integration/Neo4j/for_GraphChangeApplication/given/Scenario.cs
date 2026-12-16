// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Neo4j.Integration.for_GraphChangeApplication.given;

/// <summary>
/// Represents a named series of changesets.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="Steps">The changesets, in order.</param>
public record Scenario(string Name, IReadOnlyList<Step> Steps);
