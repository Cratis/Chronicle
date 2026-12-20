// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// Holds reserved database-local provenance names and validates ordinary sink destinations.
/// </summary>
public static class SinkProvenanceNames
{
    /// <summary>
    /// The Chronicle-owned singleton marker collection or table.
    /// </summary>
    public const string Metadata = "__cratis_sink_provenance";

    /// <summary>
    /// The Chronicle-owned database inventory state table.
    /// </summary>
    public const string Inventory = "__cratis_sink_inventory";

    /// <summary>
    /// The Chronicle-owned ledger of the last event applied per partition by <see cref="SinkWriteMode.ExactlyOnce"/> writes.
    /// </summary>
    public const string AppliedLedger = "__cratis_sink_applied";

    /// <summary>
    /// Rejects metadata names, including names a provider compares without case sensitivity.
    /// </summary>
    /// <param name="destination">The ordinary destination.</param>
    /// <exception cref="InvalidOperationException">The destination is reserved for provenance metadata.</exception>
    public static void EnsureNotReserved(string destination)
    {
        if (string.Equals(destination, Metadata, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(destination, Inventory, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(destination, AppliedLedger, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Read-model storage is not available.");
        }
    }
}
