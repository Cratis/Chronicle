// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>Requires acknowledged, fresh markers to become visible in the real projection sink.</summary>
internal static class RecoveryFence
{
    const int Polls = 60;

    /// <summary>Gets the delay between observation attempts.</summary>
    internal static TimeSpan PollInterval { get; } = TimeSpan.FromSeconds(1);

    /// <summary>Polls each required target once a second, retaining acknowledged markers between polls.</summary>
    /// <param name="targets">The client and namespace pairs whose markers are required.</param>
    /// <param name="clock">The clock for polling and the fence deadline.</param>
    /// <param name="cancellation">The case lifetime.</param>
    /// <returns>Whether all required markers appeared before the fence closed.</returns>
    internal static async Task<bool> Observe(
        IReadOnlyList<(IRecoveryClient Client, string Namespace)> targets,
        TimeProvider clock,
        CancellationToken cancellation)
    {
        using var window = new CancellationTokenSource(Polls * PollInterval, clock);
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellation, window.Token);
        var polls = targets.Select(target => Observe(target.Client, target.Namespace, clock, budget.Token));
        try
        {
            return (await Task.WhenAll(polls).WaitAsync(budget.Token)).All(visible => visible);
        }
        catch (OperationCanceledException) when (window.IsCancellationRequested && !cancellation.IsCancellationRequested)
        {
            return false;
        }
    }

    static async Task<bool> Observe(IRecoveryClient client, string @namespace, TimeProvider clock, CancellationToken cancellation)
    {
        ShapeMarker? marker = null;
        for (var poll = 0; poll < Polls; poll++)
        {
            cancellation.ThrowIfCancellationRequested();
            marker ??= await client.AppendMarker(@namespace, cancellation);
            if (marker is not null && await client.ReadMarker(marker, cancellation)) return true;
            if (poll + 1 < Polls) await Task.Delay(PollInterval, clock, cancellation);
        }
        return false;
    }
}
