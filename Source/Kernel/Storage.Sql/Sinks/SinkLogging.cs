// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// Replay recovery diagnostics for <see cref="Sink"/>.
/// </summary>
internal static partial class SinkLogging
{
    [LoggerMessage(LogLevel.Warning, "SQL replay for read model {ReadModel} was refused because table {ReplayTable} belongs to read model {Owner}")]
    internal static partial void RefusedReplayOfTableOwnedByAnotherReadModel(this ILogger<Sink> logger, string readModel, string replayTable, string owner);

    [LoggerMessage(LogLevel.Warning, "PostgreSQL session time zone {TimeZone} is unknown, so date and time keys of read model {ReadModel} are looked up as text")]
    internal static partial void UnknownSessionTimeZone(this ILogger<Sink> logger, string readModel, string timeZone);

    [LoggerMessage(LogLevel.Warning, "SQL index for {ReadModel} at {PropertyPath} was not created: {Reason}")]
    internal static partial void IndexNotCreated(this ILogger<Sink> logger, string readModel, string propertyPath, string reason);

    [LoggerMessage(LogLevel.Warning, "SQL array index for {ReadModel} at {PropertyPath}: direction is ignored because PostgreSQL GIN indexes are unordered")]
    internal static partial void ArrayIndexDirectionIgnored(this ILogger<Sink> logger, string readModel, string propertyPath);

    [LoggerMessage(LogLevel.Warning, "SQL index for {ReadModel} at {PropertyPath} could not be created; the read model keeps working without it")]
    internal static partial void IndexCreationFailed(this ILogger<Sink> logger, Exception exception, string readModel, string propertyPath);

    [LoggerMessage(LogLevel.Warning, "SQL replay for {EventStore}/{Namespace}/{ReadModel} preserved markerless backup {OriginalTable} as {RecoveryTable} because the revert identifier was truncated. The recovery table may hold an older backup or the previous read-model state from an interrupted pre-upgrade promotion. It is not subject to replay retention; inspect it before removing it manually.")]
    internal static partial void PreservedLegacyReplayBackup(this ILogger<Sink> logger, string eventStore, string @namespace, string readModel, string originalTable, string recoveryTable);

    [LoggerMessage(LogLevel.Information, "SQL read model table {ReadModel} keeps the synthesized key column {KeyColumn}; the identifier {Identifier} is stored as a regular column")]
    internal static partial void LegacyKeyKept(this ILogger<Sink> logger, string readModel, string keyColumn, string identifier);

    [LoggerMessage(LogLevel.Warning, "SQL read model {ReadModel} has a composite key that cannot be rebuilt from its stored id ({Reason}); instances are returned without their key. Rows whose key parts contain '_' or are empty may also share a row with another key; replaying the read model does not change this until the key format changes (#5335).")]
    internal static partial void CompositeKeyNotRebuilt(this ILogger<Sink> logger, string readModel, string reason);

    [LoggerMessage(LogLevel.Error, "SQL read model {ReadModel}: the outcome of the multi-write cycle for sequence number {SequenceNumber} (receipt {ReceiptId}) is unknown and too old to verify. It is not applied again; decide on a replay.")]
    internal static partial void CycleOutcomeUnknown(this ILogger<Sink> logger, string readModel, long sequenceNumber, Guid receiptId);

    [LoggerMessage(LogLevel.Error, "SQL read model {ReadModel}: the table of applied positions is not available ({Reason}), so a projection that collapses event sources onto it cannot be written exactly once. Provision the table with the schema command.")]
    internal static partial void AppliedPositionsUnavailable(this ILogger<Sink> logger, string readModel, string reason);

    [LoggerMessage(LogLevel.Warning, "SQL read model {ReadModel}: the receipt of a finished multi-write cycle could not be cleaned up; it is swept later")]
    internal static partial void CycleReceiptCleanupFailed(this ILogger<Sink> logger, Exception exception, string readModel);
}
