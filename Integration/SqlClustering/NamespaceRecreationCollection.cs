// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Integration.SqlClustering;

/// <summary>
/// Runs the namespace recreation specifications on their own, after the parallel cluster specifications.
/// </summary>
/// <remarks>
/// Each specification starts a database and three kernel nodes. Running one more cluster beside the others overloaded the
/// shared CI runner until the SQL Server reminder table reads timed out during cluster start.
/// </remarks>
[CollectionDefinition(nameof(NamespaceRecreationCollection), DisableParallelization = true)]
public sealed class NamespaceRecreationCollection;
