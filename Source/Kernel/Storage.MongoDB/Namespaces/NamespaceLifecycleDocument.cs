// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Namespaces;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Namespaces;

/// <summary>Encodes the complete control record without relying on application BSON conventions.</summary>
internal static class NamespaceLifecycleDocument
{
    /// <summary>Encodes control state under a case-insensitive namespace identity.</summary>
    /// <param name="state">The complete state.</param>
    /// <returns>The replacement document.</returns>
    internal static BsonDocument Encode(NamespaceLifecycle state)
    {
        var document = new BsonDocument
        {
            { "_id", state.Namespace.Value.ToUpperInvariant() },
            { "name", state.Namespace.Value },
            { "incarnation", Uuid(state.Incarnation.Value) },
            { "created", Timestamp(state.Created) },
            { "revision", state.Revision },
            { "previousIncarnation", state.PreviousIncarnation is { } previous ? Uuid(previous.Value) : BsonNull.Value },
            { "notifyOnOpen", state.NotifyOnOpen },
            { "status", (int)state.Status },
            { "operationId", Uuid(state.OperationId) },
            { "stage", (int)state.Stage },
            { "stageAttempts", state.StageAttempts },
            { "totalAttempts", state.TotalAttempts },
            { "budgetStartAttempts", state.BudgetStartAttempts },
            { "attemptInProgress", state.AttemptInProgress },
            { "destructiveAttemptOutstanding", state.DestructiveAttemptOutstanding },
            { "destructiveActionIssued", state.DestructiveActionIssued },
            { "lastAttemptAt", Timestamp(state.LastAttemptAt) },
            { "retryAt", Timestamp(state.RetryAt) },
            { "deadline", Timestamp(state.Deadline) },
            { "lastFailure", state.LastFailure },
            { "reactionsSettleThrough", state.ReactionsSettleThrough is { } settleThrough ? new BsonInt64((long)settleThrough.Value) : BsonNull.Value }
        };
        if (state.StorageName is not null) document.Add("storageName", state.StorageName);
        if (state.DataGeneration != 0) document.Add("dataGeneration", state.DataGeneration);
        return document;
    }

    /// <summary>Decodes the original display casing and complete recovery evidence.</summary>
    /// <param name="document">The stored document.</param>
    /// <returns>The control state.</returns>
    internal static NamespaceLifecycle Decode(BsonDocument document) => new(
        document["name"].AsString,
        new(ReadUuid(document["incarnation"])),
        ReadTimestamp(document["created"])!.Value)
    {
        StorageName = document.GetValue("storageName", BsonNull.Value) is { IsBsonNull: false } storageName ? storageName.AsString : null,
        DataGeneration = document.GetValue("dataGeneration", 0L).AsInt64,
        Revision = document["revision"].AsInt64,
        PreviousIncarnation = document["previousIncarnation"].IsBsonNull ? null : new(ReadUuid(document["previousIncarnation"])),
        NotifyOnOpen = document["notifyOnOpen"].AsBoolean,
        Status = (NamespaceLifecycleStatus)document["status"].AsInt32,
        OperationId = ReadUuid(document["operationId"]),
        Stage = (NamespaceRemovalStage)document["stage"].AsInt32,
        StageAttempts = document["stageAttempts"].AsInt32,
        TotalAttempts = document["totalAttempts"].AsInt32,

        // Absent on records written before the budget boundary was stored; those have only had their first budget.
        BudgetStartAttempts = document.GetValue("budgetStartAttempts", 0).AsInt32,
        AttemptInProgress = document["attemptInProgress"].AsBoolean,
        DestructiveAttemptOutstanding = document["destructiveAttemptOutstanding"].AsBoolean,
        DestructiveActionIssued = document["destructiveActionIssued"].AsBoolean,
        LastAttemptAt = ReadTimestamp(document["lastAttemptAt"]),
        RetryAt = ReadTimestamp(document["retryAt"]),
        Deadline = ReadTimestamp(document["deadline"]),
        LastFailure = document["lastFailure"].AsString,

        // Absent on records written before removal waited for reactions; those have nothing to wait for.
        ReactionsSettleThrough = document.GetValue("reactionsSettleThrough", BsonNull.Value) is { IsBsonNull: false } settleThrough
            ? new EventSequenceNumber((ulong)settleThrough.ToInt64())
            : null
    };

    static BsonBinaryData Uuid(Guid value) => new(value, GuidRepresentation.Standard);

    static Guid ReadUuid(BsonValue value) => value.AsBsonBinaryData.ToGuid(GuidRepresentation.Standard);

    static BsonValue Timestamp(DateTimeOffset? value) => value is { } time ? new BsonString(time.ToString("O", CultureInfo.InvariantCulture)) : BsonNull.Value;

    static DateTimeOffset? ReadTimestamp(BsonValue value) => value.IsBsonNull ? null : DateTimeOffset.Parse(value.AsString, CultureInfo.InvariantCulture, DateTimeStyles.None);
}
