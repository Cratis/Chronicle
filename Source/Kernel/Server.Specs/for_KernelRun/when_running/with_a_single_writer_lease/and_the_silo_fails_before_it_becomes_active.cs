// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clustering;

namespace Cratis.Chronicle.Server.for_KernelRun.when_running.with_a_single_writer_lease;

/// <summary>
/// Orleans binds the silo port in the stage that takes the lease, so a port that is in use fails here.
/// </summary>
public class and_the_silo_fails_before_it_becomes_active : given.a_kernel_with_a_single_writer_lease
{
    readonly InvalidOperationException _failure = new("The port is in use");
    Exception _error;

    void Establish() => BuildHost(ServiceLifecycleStage.RuntimeInitialize - 1, _ => Task.FromException(_failure));

    async Task Because() => _error = await Catch.Exception(Run);

    [Fact] void should_rethrow_the_startup_failure() => _error.ShouldEqual(_failure);
    [Fact] void should_release_the_lease() => _leaseStorage.Received(1).Release(Arg.Any<SingleWriterLeaseOwner>(), Arg.Any<CancellationToken>());
    [Fact] void should_release_it_while_the_services_are_available() => _servicesWereAvailable.ShouldBeTrue();
}
