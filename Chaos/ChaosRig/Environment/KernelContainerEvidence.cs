// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// A Docker inspect snapshot. RestartCount is Docker's counter, not a count of manual starts;
/// StartedAt identifies the current start. ExitCode and OOMKilled only describe the latest state.
/// </summary>
/// <param name="RestartCount">The restart count reported by Docker.</param>
/// <param name="StartedAt">The timestamp of the last start of this container.</param>
/// <param name="ExitCode">The exit code in the inspected state.</param>
/// <param name="OOMKilled">Whether Docker reports an OOM kill in the inspected state.</param>
internal sealed record KernelContainerEvidence(int RestartCount, DateTimeOffset StartedAt, int ExitCode, bool OOMKilled)
{
    /// <summary>The narrow Docker inspect template for lifecycle evidence.</summary>
    internal const string LifecycleFormat = "{{.RestartCount}} {{.State.StartedAt}} {{.State.ExitCode}} {{.State.OOMKilled}} {{.State.Running}}";

    /// <summary>The Docker inspect template for the effective memory limit in bytes.</summary>
    internal const string MemoryFormat = "{{.HostConfig.Memory}}";

    /// <summary>Gets whether Docker reports the container is running.</summary>
    internal required bool Running { get; init; }

    /// <summary>Parses Docker lifecycle evidence, returning null when evidence is incomplete or invalid.</summary>
    /// <param name="output">The output from the lifecycle inspect template.</param>
    /// <returns>The snapshot, or null if the evidence is unverified.</returns>
    internal static KernelContainerEvidence? Parse(string output)
    {
        var fields = output.Trim().Split(' ');
        if (fields.Length != 5 ||
            !DateTimeOffset.TryParse(fields[1], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var startedAt) ||
            startedAt == DateTimeOffset.MinValue)
        {
            return null;
        }

        if (!int.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out var restartCount) ||
            !int.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out var exitCode))
        {
            return null;
        }

        if (!bool.TryParse(fields[3], out var oomKilled) || !bool.TryParse(fields[4], out var running))
        {
            return null;
        }

        return new(restartCount, startedAt, exitCode, oomKilled) { Running = running };
    }

    /// <summary>Checks that Docker reports the requested positive memory limit in bytes.</summary>
    /// <param name="requestedBytes">The configured memory cap, if present.</param>
    /// <param name="output">The output from inspecting the memory cap.</param>
    /// <returns>Whether the inspected cap matches the positive configured limit.</returns>
    internal static bool MemoryLimitMatches(long? requestedBytes, string output) =>
        requestedBytes is > 0 &&
        long.TryParse(output.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var effectiveBytes) &&
        effectiveBytes == requestedBytes;
}
