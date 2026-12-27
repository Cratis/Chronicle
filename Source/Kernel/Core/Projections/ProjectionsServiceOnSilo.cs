// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.DependencyInjection;
using Orleans.Runtime.Services;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Represents an implementation of <see cref="IProjectionsServiceOnSilo"/>.
/// </summary>
/// <param name="serviceProvider">The <see cref="IServiceProvider"/> used to reach the grain service of a silo.</param>
[Singleton]
public class ProjectionsServiceOnSilo(IServiceProvider serviceProvider) : GrainServiceClient<IProjectionsService>(serviceProvider), IProjectionsServiceOnSilo
{
    /// <inheritdoc/>
    public IProjectionsService Get(SiloAddress silo) => GetGrainService(silo);
}
