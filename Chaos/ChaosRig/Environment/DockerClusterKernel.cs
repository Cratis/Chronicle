// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Net;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// One independently managed kernel container with a fixed run-owned client port.
/// </summary>
/// <param name="runId">The isolated run identity, also used for cluster and service membership.</param>
/// <param name="name">The node identity within the run.</param>
/// <param name="hostPort">The reserved host port for this node.</param>
/// <param name="memoryLimitBytes">The optional memory cap for this node.</param>
internal sealed class DockerClusterKernel(string runId, string name, int hostPort, long? memoryLimitBytes)
{
    /// <summary>The advertised port used for silo-to-silo communication.</summary>
    internal const int SiloPort = 11111;
    const int ClientPort = 35000;
    const string AdvertiseContainerIP = "export Cratis__Chronicle__Clustering__AdvertisedIP=$(hostname -i); exec /app/entrypoint.sh";

    /// <summary>Gets Docker's identity for this container after creation.</summary>
    internal string Id { get; private set; } = string.Empty;

    /// <summary>Gets the kernel's address on the dedicated Docker network.</summary>
    internal IPAddress Address { get; private set; } = IPAddress.None;

    /// <summary>Gets the stable loopback client endpoint.</summary>
    internal string Endpoint => $"127.0.0.1:{hostPort}";

    /// <summary>Gets whether Docker verified an explicit memory limit for this kernel.</summary>
    internal bool MemoryLimitVerified { get; private set; }

    /// <summary>Creates and starts the kernel on the run network using the supplied local image identity.</summary>
    /// <param name="imageId">The local image identity.</param>
    /// <param name="network">The name of the run-owned bridge network.</param>
    /// <param name="reservation">The host port reservation to release immediately before start.</param>
    /// <param name="cancellation">The setup deadline.</param>
    /// <returns>The start and inspection task.</returns>
    /// <exception cref="InvalidOperationException">The configured memory limit did not match Docker's effective limit.</exception>
    internal async Task Start(string imageId, string network, HostPortReservation reservation, CancellationToken cancellation)
    {
        reservation.Dispose();
        Id = (await NativeCommand.Run("docker", StartArguments(imageId, network), cancellation)).Trim();
        await DockerEnvironment.LogMapping((Id, name, ClientPort, hostPort), "started", verify: true, cancellation);
        Address = await ReadAddress(cancellation);
        if (memoryLimitBytes is null) return;

        MemoryLimitVerified = KernelContainerEvidence.MemoryLimitMatches(memoryLimitBytes, await Inspect(KernelContainerEvidence.MemoryFormat, cancellation));
        if (!MemoryLimitVerified) throw new InvalidOperationException($"Docker did not verify the requested memory limit for {name}.");
    }

    /// <summary>Waits for the kernel's ready endpoint.</summary>
    /// <param name="cancellation">The readiness deadline.</param>
    /// <returns>The readiness task.</returns>
    internal Task WaitForReady(CancellationToken cancellation) => DockerEnvironment.WaitForKernel(hostPort, cancellation);

    /// <summary>Stops this kernel without removing its container or port binding.</summary>
    /// <param name="cancellation">The control-operation deadline.</param>
    /// <returns>The stop task.</returns>
    internal Task Stop(CancellationToken cancellation) => NativeCommand.Run("docker", ["stop", Id], cancellation);

    /// <summary>Writes this kernel's container output, stdout and stderr interleaved, to a file in the directory.</summary>
    /// <param name="directory">The run output directory.</param>
    /// <param name="cancellation">The capture deadline.</param>
    /// <returns>The capture task.</returns>
    internal Task CaptureLogs(string directory, CancellationToken cancellation) =>
        NativeCommand.Run("sh", ["-c", "docker logs \"$0\" > \"$1\" 2>&1", Id, Path.Combine(directory, $"{name}.log")], cancellation);

    /// <summary>Freezes this kernel without restarting it.</summary>
    /// <param name="cancellation">The control-operation deadline.</param>
    /// <returns>The pause task.</returns>
    internal Task Pause(CancellationToken cancellation) => ContainerSignals.Pause(Id, cancellation);

    /// <summary>Resumes this frozen kernel without restarting it.</summary>
    /// <param name="cancellation">The control-operation deadline.</param>
    /// <returns>The resume task.</returns>
    internal Task Unpause(CancellationToken cancellation) => ContainerSignals.Unpause(Id, cancellation);

    /// <summary>Starts this stopped container again using its original port binding.</summary>
    /// <param name="cancellation">The control-operation deadline.</param>
    /// <returns>The restart and mapping verification task.</returns>
    internal async Task Restart(CancellationToken cancellation)
    {
        await DockerEnvironment.Restart((Id, name, ClientPort, hostPort), cancellation);
        Address = await ReadAddress(cancellation);
    }

    /// <summary>Reads the current start and exit evidence for this kernel.</summary>
    /// <param name="cancellation">The inspect deadline.</param>
    /// <returns>The current Docker lifecycle snapshot.</returns>
    /// <exception cref="InvalidDataException">Docker returned incomplete or invalid lifecycle evidence.</exception>
    internal async Task<KernelContainerEvidence> ReadLifecycle(CancellationToken cancellation) =>
        KernelContainerEvidence.Parse(await Inspect(KernelContainerEvidence.LifecycleFormat, cancellation))
        ?? throw new InvalidDataException($"Docker did not return lifecycle evidence for {name}.");

    /// <summary>Builds the run-labeled create and start command without invoking Docker.</summary>
    /// <param name="imageId">The local image identity.</param>
    /// <param name="network">The name of the run-owned bridge network.</param>
    /// <returns>The arguments to pass directly to Docker.</returns>
    internal IReadOnlyList<string> StartArguments(string imageId, string network)
    {
        string[] memory = memoryLimitBytes is long bytes ? ["--memory", bytes.ToString(CultureInfo.InvariantCulture)] : [];
        return
        [
            "run", "--detach", "--pull=never", "--label", Cleanup.RunLabel(runId),
            "--name", $"chronicle-chaos-{runId}-{name}", "--network", network,
            "--publish", $"{Endpoint}:{ClientPort}", ..memory,
            "--entrypoint", "/usr/bin/tini",
            "--env", "DOTNET_ENVIRONMENT=Development",
            "--env", "ASPNETCORE_ENVIRONMENT=Development",
            "--env", "Cratis__Chronicle__Storage__Type=MongoDB",
            "--env", "Cratis__Chronicle__Storage__ConnectionDetails=mongodb://mongo:27017/?replicaSet=rs0",
            "--env", "Cratis__Chronicle__Clustering__Type=MongoDB",
            "--env", $"Cratis__Chronicle__Clustering__ClusterId={runId}",
            "--env", $"Cratis__Chronicle__Clustering__ServiceId={runId}",
            "--env", $"Cratis__Chronicle__Clustering__SiloPort={SiloPort}",
            "--env", "Cratis__Chronicle__Authentication__Enabled=false",
            "--env", "Cratis__Chronicle__Tls__Enabled=false",
            "--env", "Cratis__Chronicle__Health__Tls=false",
            ..ExtraEnvironment(),
            imageId, "--", "/bin/bash", "-c", AdvertiseContainerIP
        ];
    }

    /// <summary>
    /// Reads extra kernel settings for an experiment from CHRONICLE_CHAOS_KERNEL_ENV, as Name=Value pairs separated
    /// by semicolons, so one setting can be changed for a run without editing the rig.
    /// </summary>
    static IEnumerable<string> ExtraEnvironment() =>
        (System.Environment.GetEnvironmentVariable("CHRONICLE_CHAOS_KERNEL_ENV") ?? string.Empty)
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .SelectMany(setting => new[] { "--env", setting });

    async Task<IPAddress> ReadAddress(CancellationToken cancellation) =>
        IPAddress.Parse((await Inspect("{{range .NetworkSettings.Networks}}{{.IPAddress}}{{end}}", cancellation)).Trim());

    Task<string> Inspect(string format, CancellationToken cancellation) =>
        NativeCommand.Run("docker", ["inspect", "--format", format, Id], cancellation);
}
