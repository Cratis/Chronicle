// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Imports;

/// <summary>
/// Paces the import commit between chunks in integration specs.
/// </summary>
internal static class ImportCommitGate
{
    /// <summary>
    /// Waits for the fixture to release the hold or for the job to stop.
    /// </summary>
    /// <param name="directory">The directory containing the hold file.</param>
    /// <param name="cancellationToken">Cancellation requested by the job.</param>
    /// <returns>Awaitable task.</returns>
    internal static async Task WhileHeld(string directory, CancellationToken cancellationToken)
    {
        var hold = Path.Combine(directory, "hold");
        while (File.Exists(hold))
        {
            await Task.Delay(20, cancellationToken);
        }
    }
}
