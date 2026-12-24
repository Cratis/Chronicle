// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clustering;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Server.given;
using Cratis.Chronicle.SingleWriter;
using Cratis.Chronicle.Storage.SingleWriter;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Server.for_KernelRun.given;

/// <summary>
/// A real silo that takes the single-writer lease and does not finish starting.
/// </summary>
public class a_kernel_with_a_single_writer_lease : Specification
{
    protected ISingleWriterLeaseStorage _leaseStorage;
    protected CancellationTokenSource _stopRequest;
    protected IHost _host;
    protected bool _servicesWereAvailable;
    protected bool _siloWorkHadStoppedAtRelease;
    bool _siloWorkStopped;

    void Establish()
    {
        _stopRequest = new();
        _leaseStorage = Substitute.For<ISingleWriterLeaseStorage>();
        _leaseStorage.TryAcquire(Arg.Any<SingleWriterLeaseClaim>(), Arg.Any<CancellationToken>()).Returns(new SingleWriterLeaseAttempt(true, null));
        _leaseStorage.Renew(Arg.Any<SingleWriterLeaseOwner>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns(true);
        _leaseStorage.Release(Arg.Any<SingleWriterLeaseOwner>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _siloWorkHadStoppedAtRelease = _siloWorkStopped;
            _servicesWereAvailable = Catch.Exception(() => _host.Services.GetRequiredService<IHostEnvironment>()) is null;
            return Task.CompletedTask;
        });
    }

    void Destroy() => _stopRequest.Dispose();

    protected void BuildHost(int stage, Func<CancellationToken, Task> end)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new());
        builder.UseOrleans(silo =>
        {
            silo.UseLocalhostClustering(LoopbackPorts.Take(), LoopbackPorts.Take(), serviceId: Guid.NewGuid().ToString(), clusterId: Guid.NewGuid().ToString());
            silo.AddSingleWriterLease();
        });
        builder.Services.AddSingleton(Options.Create(new ChronicleOptions()));
        builder.Services.AddSingleton(_leaseStorage);
        builder.Services.AddSingleton(Substitute.For<IShutdownDrainBudget>());
        builder.Services.AddSingleton(Substitute.For<ISingleWriterLeaseFailFast>());
        builder.Services.AddSingleton<ILifecycleParticipant<ISiloLifecycle>>(new a_silo_that_ends_starting(stage, end, () => _siloWorkStopped = true));
        _host = builder.Build();
    }

    internal Task<KernelRunResult> Run() => KernelRun.RunAsync(_host, _stopRequest.Token).WaitAsync(TimeSpan.FromSeconds(60));
}
