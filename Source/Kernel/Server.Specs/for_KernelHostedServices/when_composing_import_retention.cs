// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Imports;
using Microsoft.Extensions.DependencyInjection;
using Orleans.Runtime;

namespace Cratis.Chronicle.Server.for_KernelHostedServices;

public class when_composing_import_retention : given.the_kernel_services
{
    ServiceDescriptor[] _participants;

    void Because() => _participants = [.. _services.Where(_ => _.ServiceType == typeof(ILifecycleParticipant<ISiloLifecycle>) && _.ImplementationType == typeof(ImportRetention))];

    [Fact] void should_start_it_with_the_silo_once() => _participants.Length.ShouldEqual(1);
}
