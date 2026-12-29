// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.Releases;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Server.for_KernelHostedServices;

/// <summary>
/// Without the registration, or without the releases its floor needs, an owed rebuild would silently never start.
/// </summary>
public class when_composing_the_constraint_reindex_reconciliation : given.the_kernel_services
{
    [Fact] void should_take_part_in_the_silo_lifecycle_once() => _services.Count(_ =>
        _.ServiceType == typeof(ILifecycleParticipant<ISiloLifecycle>) &&
        _.ImplementationType == typeof(ConstraintReindexReconciliation)).ShouldEqual(1);

    [Fact] void should_know_the_releases_of_the_cluster() => _services.Any(_ => _.ServiceType == typeof(IClusterReleases)).ShouldBeTrue();
}
