// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clustering;

namespace Cratis.Chronicle.Server.for_KernelRun.when_running.with_a_single_writer_lease;

public class and_a_stop_is_requested_before_the_silo_becomes_active : given.a_kernel_with_a_single_writer_lease
{
    KernelRunResult _result;

    void Establish() => BuildHost(ServiceLifecycleStage.RuntimeInitialize, async cancellationToken =>
    {
        await _stopRequest.CancelAsync();
        await new TaskCompletionSource().Task.WaitAsync(cancellationToken);
    });

    async Task Because() => _result = await Run();

    [Fact] void should_be_a_stop_during_startup() => _result.Outcome.ShouldEqual(KernelRunOutcome.StoppedDuringStartup);
    [Fact] void should_release_the_lease() => _leaseStorage.Received(1).Release(Arg.Any<SingleWriterLeaseOwner>(), Arg.Any<CancellationToken>());
    [Fact] void should_release_it_while_the_services_are_available() => _servicesWereAvailable.ShouldBeTrue();
}
