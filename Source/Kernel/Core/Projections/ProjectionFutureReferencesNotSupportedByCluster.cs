// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections;

/// <summary>
/// The exception that is thrown when a projection future reference is added before every silo in the cluster can read it.
/// </summary>
[GenerateSerializer]
public class ProjectionFutureReferencesNotSupportedByCluster()
    : Exception("The cluster cannot store projection future references yet.");
