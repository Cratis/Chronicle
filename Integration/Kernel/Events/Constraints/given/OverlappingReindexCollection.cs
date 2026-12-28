// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Kernel.Integration.Events.Constraints.given;

/// <summary>
/// Isolates the silo whose outgoing call filter holds a constraint rebuild.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class OverlappingReindexCollection : ICollectionFixture<OverlappingReindexFixture>
{
    /// <summary>
    /// The collection's name.
    /// </summary>
    public const string Name = "Constraint definition change during a running reindex";
}
