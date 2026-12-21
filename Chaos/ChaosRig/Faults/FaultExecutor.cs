// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using DotNet.Testcontainers.Containers;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Applies scheduled faults and restores the dedicated workload environment.
/// </summary>
/// <param name="environment">The fault-target containers.</param>
/// <param name="producer">The producer process.</param>
/// <param name="consumer">The consumer process.</param>
internal sealed class FaultExecutor(DockerEnvironment environment, ChildWorker producer, ChildWorker consumer)
{
    readonly HashSet<ChildWorker> _killed = [];
    readonly List<KernelExit> _kernelExits = [];

    /// <summary>Gets the unscheduled kernel exits observed while resuming fault targets.</summary>
    public IReadOnlyList<KernelExit> KernelExits => _kernelExits;

    /// <summary>
    /// Applies the fault schedule over the workload duration.
    /// </summary>
    /// <param name="schedule">The ordered fault schedule.</param>
    /// <param name="duration">The workload duration.</param>
    /// <param name="cancellation">The run cancellation token.</param>
    /// <returns>The schedule execution task.</returns>
    public async Task Run(IReadOnlyList<ScheduledFault> schedule, TimeSpan duration, CancellationToken cancellation)
    {
        var clock = Stopwatch.StartNew();
        try
        {
            foreach (var fault in schedule)
            {
                await DelayUntil(fault.At, clock, cancellation);
                EnsureWorkers();
                Console.WriteLine($"FAULT {fault.At.TotalSeconds:F1}s {fault.Kind} resume={fault.Resume}");
                await Execute(fault, cancellation);
            }
            await DelayUntil(duration, clock, cancellation);
            EnsureWorkers();
        }
        finally
        {
            // CONT must not depend on the canceled run token or a spawned control process.
            try
            {
                producer.Resume();
            }
            finally
            {
                consumer.Resume();
            }
        }
    }

    /// <summary>
    /// Resumes or restarts all fault targets before settling.
    /// </summary>
    /// <param name="cancellation">The recovery cancellation token.</param>
    /// <returns>The recovery task.</returns>
    public async Task Recover(CancellationToken cancellation)
    {
        await ResumeContainer(environment.Mongo, null, cancellation);
        if (consumer.IsRunning) await consumer.Signal("CONT", cancellation);
        else await consumer.Start(cancellation);
        if (producer.IsRunning) await producer.Signal("CONT", cancellation);
        else await producer.Start(cancellation);
    }

    /// <summary>
    /// Restores the kernel after Mongo because a storage outage can make it self-fence.
    /// </summary>
    /// <typeparam name="T">The fault target identity type.</typeparam>
    /// <param name="container">The target whose fault is being resumed.</param>
    /// <param name="mongo">The Mongo target.</param>
    /// <param name="kernel">The dependent kernel target.</param>
    /// <returns>The dependency-ordered targets that must recover before dependent workers restart.</returns>
    internal static IReadOnlyList<T> RecoveryOrder<T>(T container, T mongo, T kernel) =>
        EqualityComparer<T>.Default.Equals(container, mongo) ? [mongo, kernel] : [container];

    static bool IsKill(FaultKind kind) => kind is FaultKind.KillKernel or FaultKind.KillMongo or FaultKind.KillProducer or FaultKind.KillConsumer;

    static Task DelayUntil(TimeSpan at, Stopwatch clock, CancellationToken cancellation) => Task.Delay(at > clock.Elapsed ? at - clock.Elapsed : TimeSpan.Zero, cancellation);

    static async Task<KernelExit?> ReadUnexpectedExit(IContainer kernel, FaultKind? fault, CancellationToken cancellation)
    {
        var inspect = await NativeCommand.Run("docker", ["inspect", "--format", KernelContainerEvidence.LifecycleFormat, kernel.Id], cancellation);
        var state = KernelContainerEvidence.Parse(inspect) ?? throw new InvalidDataException("Docker did not return lifecycle evidence for the chaos kernel.");
        if (state.Running) return null;

        var leaseFailFast = false;
        if (fault is FaultKind.StopMongo or FaultKind.KillMongo && !state.OOMKilled)
        {
            // Logs survive a restart; only use lines from the stopped instance, not previous fault pairs.
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            deadline.CancelAfter(TimeSpan.FromSeconds(30));
            var (stdout, stderr) = await kernel.GetLogsAsync(since: state.StartedAt.UtcDateTime, ct: deadline.Token).WaitAsync(deadline.Token);
            leaseFailFast = KernelExit.HasLeaseFailFast(stdout) || KernelExit.HasLeaseFailFast(stderr);
        }
        return new(state.ExitCode, state.OOMKilled, leaseFailFast);
    }

    async Task Execute(ScheduledFault fault, CancellationToken cancellation)
    {
        if (fault.Kind is FaultKind.KillKernel or FaultKind.StopKernel or FaultKind.KillMongo or FaultKind.StopMongo)
        {
            await ContainerFault(fault, cancellation);
            return;
        }
        var worker = fault.Kind is FaultKind.KillProducer or FaultKind.StopProducer ? producer : consumer;
        if (!IsKill(fault.Kind))
        {
            await worker.Signal(fault.Resume ? "CONT" : "STOP", cancellation);
            return;
        }
        await WorkerKill(worker, fault.Resume, cancellation);
    }

    async Task ContainerFault(ScheduledFault fault, CancellationToken cancellation)
    {
        var container = fault.Kind is FaultKind.KillKernel or FaultKind.StopKernel ? environment.Kernel : environment.Mongo;
        if (fault.Resume)
        {
            await ResumeContainer(container, fault.Kind, cancellation);
            return;
        }
        if (IsKill(fault.Kind)) await ContainerSignals.Send(container.Id, "KILL", cancellation);
        else await ContainerSignals.Pause(container.Id, cancellation);
    }

    async Task ResumeContainer(IContainer container, FaultKind? fault, CancellationToken cancellation)
    {
        // A resumed Mongo fault must restore a self-fenced kernel before the next worker start.
        foreach (var target in RecoveryOrder(container, environment.Mongo, environment.Kernel))
        {
            await ContainerSignals.Unpause(target.Id, cancellation);
            if (target == environment.Kernel) await RestoreKernel(fault, cancellation);
            else await environment.Restart(target, cancellation);
        }
    }

    async Task RestoreKernel(FaultKind? fault, CancellationToken cancellation)
    {
        var kernel = environment.Kernel;
        var exit = fault == FaultKind.KillKernel ? null : await ReadUnexpectedExit(kernel, fault, cancellation);
        await environment.Restart(kernel, cancellation);
        await environment.WaitForKernel(cancellation);
        if (exit is not null) _kernelExits.Add(exit with { Restored = true });
    }

    async Task WorkerKill(ChildWorker worker, bool resume, CancellationToken cancellation)
    {
        if (resume)
        {
            await worker.Start(cancellation);
            _killed.Remove(worker);
            return;
        }
        _killed.Add(worker);
        await worker.Kill();
    }

    void EnsureWorkers()
    {
        foreach (var worker in new[] { producer, consumer })
        {
            if (!worker.IsRunning && !_killed.Contains(worker)) throw new InvalidOperationException("A worker exited outside its scheduled kill; inspect child logs.");
        }
    }
}
