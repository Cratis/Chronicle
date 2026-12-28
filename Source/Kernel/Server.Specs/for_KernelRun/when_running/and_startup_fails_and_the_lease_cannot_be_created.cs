// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.SingleWriter;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Cratis.Chronicle.Server.for_KernelRun.when_running;

public class and_startup_fails_and_the_lease_cannot_be_created : given.a_host
{
    readonly InvalidOperationException _failure = new("The service failed to start");
    Exception _error;

    void Establish() => BuildHost(services =>
    {
        services.AddSingleton<SingleWriterLeaseKeeper>(_ => throw new InvalidOperationException("The lease storage is not configured"));
        services.AddSingleton<IHostedService>(new given.StartFailingService(_failure));
    });

    async Task Because() => _error = await Catch.Exception(Run);

    [Fact] void should_rethrow_the_startup_failure() => _error.ShouldEqual(_failure);
}
