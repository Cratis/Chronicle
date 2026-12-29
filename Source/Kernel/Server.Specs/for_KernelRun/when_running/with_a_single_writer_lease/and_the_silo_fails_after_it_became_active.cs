// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clustering;

namespace Cratis.Chronicle.Server.for_KernelRun.when_running.with_a_single_writer_lease;

public class and_the_silo_fails_after_it_became_active : given.a_kernel_with_a_single_writer_lease
{
    readonly InvalidOperationException _failure = new("The startup task failed");
    Exception _error;

    void Establish() => BuildHost(ServiceLifecycleStage.Active, _ => Task.FromException(_failure));

    async Task Because() => _error = await Catch.Exception(Run);

    [Fact] void should_rethrow_the_startup_failure() => _error.ShouldEqual(_failure);
    [Fact] void should_release_the_lease_once() => _leaseStorage.Received(1).Release(Arg.Any<SingleWriterLeaseOwner>(), Arg.Any<CancellationToken>());
    [Fact] void should_not_release_it_before_the_silo_has_stopped_its_work() => _siloWorkHadStoppedAtRelease.ShouldBeTrue();
}
