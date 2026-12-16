// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Docker.DotNet;
using Docker.DotNet.Models;
using DotNet.Testcontainers.Configurations;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Records concurrent readiness and Docker memory samples of both kernels, including when one is stopped.
/// </summary>
/// <param name="topology">The started topology.</param>
/// <param name="interval">The sample cadence.</param>
/// <param name="timeline">The source of the current scenario phase.</param>
internal sealed class CalibrationSampler(TwoKernelDockerEnvironment topology, TimeSpan interval, CalibrationTimeline timeline)
{
    /// <summary>
    /// Appends JSON lines at each sample tick and returns the collected samples when canceled.
    /// </summary>
    /// <param name="output">The JSON lines path.</param>
    /// <param name="cancellation">Stops sampling when the scenario ends.</param>
    /// <returns>The samples to summarize.</returns>
    internal async Task<IReadOnlyList<CalibrationSample>> Collect(string output, CancellationToken cancellation)
    {
        using var docker = TestcontainersSettings.OS.DockerEndpointAuthConfig.GetDockerClientBuilder(Guid.NewGuid()).Build();
        using var http = new HttpClient
        {
            DefaultRequestVersion = HttpVersion.Version20,
            DefaultVersionPolicy = HttpVersionPolicy.RequestVersionExact
        };
        using var timer = new PeriodicTimer(interval);
        await using var writer = File.CreateText(output);
        var samples = new List<CalibrationSample>();
        try
        {
            do
            {
                var tick = await SampleBoth(http, docker, cancellation);
                foreach (var sample in tick)
                {
                    await writer.WriteLineAsync(JsonSerializer.Serialize(sample, JsonSerializerOptions.Web));
                }
                await writer.FlushAsync();
                samples.AddRange(tick);
            }
            while (await timer.WaitForNextTickAsync(cancellation));
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // Normal end of the observation window. Keep the samples already written.
        }

        return samples;
    }

    static async Task<ReadyReading> ProbeReady(HttpClient http, string endpoint, CancellationToken cancellation)
    {
        var started = Stopwatch.GetTimestamp();
        int? status = null;
        try
        {
            using var response = await http.GetAsync($"http://{endpoint}/health/ready", HttpCompletionOption.ResponseHeadersRead, cancellation);
            status = (int)response.StatusCode;
            using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(cancellation));
            return new(status, await reader.ReadLineAsync(cancellation), Stopwatch.GetElapsedTime(started).TotalMilliseconds, null);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or OperationCanceledException)
        {
            return new(status, null, Stopwatch.GetElapsedTime(started).TotalMilliseconds, exception.GetType().Name);
        }
    }

    static async Task<ContainerMemoryReading> ReadMemory(IDockerClient docker, string id, CancellationToken cancellation)
    {
        try
        {
            var firstFrame = new TaskCompletionSource<ContainerStatsResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
            var progress = new Progress<ContainerStatsResponse>(frame => firstFrame.TrySetResult(frame));
            await docker.Containers.GetContainerStatsAsync(id, new() { Stream = false, OneShot = true }, progress, cancellation);
            var stats = await firstFrame.Task.WaitAsync(cancellation);
            return stats.MemoryStats is { Limit: > 0 } memory
                ? new(memory.Usage, memory.Limit, null)
                : new(null, null, "memory stats unavailable");
        }
        catch (Exception exception) when (exception is DockerApiException or HttpRequestException or IOException or JsonException or OperationCanceledException)
        {
            return new(null, null, exception.GetType().Name);
        }
    }

    async Task<CalibrationSample[]> SampleBoth(HttpClient http, IDockerClient docker, CancellationToken cancellation)
    {
        var at = DateTimeOffset.UtcNow;
        var phase = timeline.Phase;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(interval < TimeSpan.FromSeconds(3) ? interval : TimeSpan.FromSeconds(3));
        return await Task.WhenAll(Sample(topology.First, "kernel-a"), Sample(topology.Second, "kernel-b"));

        async Task<CalibrationSample> Sample(DockerClusterKernel kernel, string name)
        {
            var ready = ProbeReady(http, kernel.Endpoint, deadline.Token);
            var memory = ReadMemory(docker, kernel.Id, deadline.Token);
            return new(at, phase, name, await ready, await memory);
        }
    }
}
