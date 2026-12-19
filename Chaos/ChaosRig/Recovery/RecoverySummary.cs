// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Reports the combined verdict without treating missing evidence as a pass.
/// </summary>
/// <param name="Cases">The verdict for each selected case.</param>
internal sealed record RecoverySummary(IReadOnlyDictionary<string, RecoveryResult> Cases)
{
    /// <summary>
    /// Gets zero for complete recovery, one for a proven violation, or two for an incomplete run.
    /// </summary>
    public int ExitCode
    {
        get
        {
            if (Cases.Values.Any(result => result.Status == RecoveryStatus.Violation)) return 1;
            return Cases.Count > 0 && Cases.Values.All(result => result.Status == RecoveryStatus.Recovered) ? 0 : 2;
        }
    }
}
