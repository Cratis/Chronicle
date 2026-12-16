// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Records the observed phases and Docker lifecycle snapshots of one scenario.
/// </summary>
internal sealed class CalibrationTimeline
{
    volatile string _phase = "setup";

    /// <summary>Gets the phase sampled on the next tick.</summary>
    internal string Phase => _phase;

    /// <summary>Gets the phase measurements, including censored observations.</summary>
    internal List<CalibrationMeasurement> Measurements { get; } = [];

    /// <summary>Gets the Docker snapshots taken immediately before and after each control operation.</summary>
    internal List<CalibrationLifecycle> Lifecycle { get; } = [];

    /// <summary>Records a named phase and exposes its name to the sampler while it runs.</summary>
    /// <param name="name">The name of the phase.</param>
    /// <param name="action">The work being observed.</param>
    /// <param name="deadline">The phase deadline token.</param>
    /// <param name="cancellation">The run cancellation token.</param>
    /// <returns>Whether the operation was reached before the deadline.</returns>
    internal async Task<bool> Observe(string name, Func<CancellationToken, Task> action, CancellationToken deadline, CancellationToken cancellation)
    {
        var previous = _phase;
        _phase = name;
        try
        {
            var observation = await CalibrationMeasurement.Observe(name, action, deadline, cancellation);
            Measurements.Add(observation);
            return observation.ElapsedMs is not null;
        }
        finally
        {
            _phase = previous;
        }
    }

    /// <summary>Captures lifecycle evidence for both kernels.</summary>
    /// <param name="topology">The started topology.</param>
    /// <param name="boundary">The fault boundary at which the evidence is collected.</param>
    /// <param name="cancellation">The run cancellation token.</param>
    /// <returns>The evidence capture task.</returns>
    internal async Task ReadLifecycle(TwoKernelDockerEnvironment topology, string boundary, CancellationToken cancellation)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));
        var at = DateTimeOffset.UtcNow;
        var evidence = await Task.WhenAll(topology.First.ReadLifecycle(deadline.Token), topology.Second.ReadLifecycle(deadline.Token));
        Lifecycle.Add(new(boundary, at, evidence[0], evidence[1]));
    }
}
