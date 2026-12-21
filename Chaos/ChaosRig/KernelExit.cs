// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Evidence for an unscheduled kernel exit seen while restoring a fault target.
/// </summary>
/// <param name="ExitCode">The stopped container's exit code.</param>
/// <param name="OomKilled">Whether Docker attributed the exit to its memory limit.</param>
/// <param name="LeaseFailFast">Whether this kernel start logged the lease-specific fail-fast during a storage fault.</param>
internal sealed record KernelExit(int ExitCode, bool OomKilled, bool LeaseFailFast)
{
    const string LeaseFailFastPrefix = "Process terminated. Single-writer lease expired for ";
    const string UnsafeStop = "; the process did not stop safely.";

    /// <summary>Gets whether the kernel reached readiness again.</summary>
    public bool Restored { get; init; }

    /// <summary>Gets whether the kernel fenced itself and the rig verified its restoration.</summary>
    public bool ExpectedFencing => ExitCode != 0 && LeaseFailFast && !OomKilled && Restored;

    /// <summary>Checks the .NET fail-fast banner, not an ordinary lease-loss log message.</summary>
    /// <param name="logs">Output from the stopped kernel process.</param>
    /// <returns>Whether the logs contain the lease-specific fail-fast banner.</returns>
    internal static bool HasLeaseFailFast(string logs) => logs.Split('\n').Any(line =>
        line.Contains(LeaseFailFastPrefix, StringComparison.Ordinal) && line.Contains(UnsafeStop, StringComparison.Ordinal));
}
