// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Branches;

/// <summary>
/// Converts between a <see cref="BranchDescriptor"/> and the document the branch catalog stores it as.
/// </summary>
/// <remarks>
/// The document is written field by field so its shape does not depend on serializer conventions: times are ISO 8601
/// strings, durations are ticks and statuses are their numeric values. The identity is the name in upper case together
/// with the identifier, so a rehearsal named in another case is the same entry.
/// </remarks>
internal static class BranchCatalogDocument
{
    /// <summary>
    /// The field holding the upper-cased name, used to find entries by name.
    /// </summary>
    internal const string NameKeyField = "nameKey";

    /// <summary>
    /// The field holding the numeric <see cref="BranchStatus"/>.
    /// </summary>
    internal const string StatusField = "status";

    /// <summary>
    /// The field indicating whether storage removal is pending.
    /// </summary>
    internal const string StorageRemovalPendingField = "storageRemovalPending";

    /// <summary>
    /// The field holding the last-changed timestamp.
    /// </summary>
    internal const string LastChangedField = "lastChanged";

    /// <summary>
    /// Get the identity of the document of an entry.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <param name="id">The <see cref="BranchId"/>.</param>
    /// <returns>The identity.</returns>
    internal static BsonDocument Id(BranchName name, BranchId id) => new()
    {
        { "name", NameKey(name) },
        { "id", id.Value }
    };

    /// <summary>
    /// Get the value an entry's name is found by.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <returns>The name in upper case.</returns>
    internal static string NameKey(BranchName name) => name.Value.ToUpperInvariant();

    /// <summary>
    /// Encode an entry.
    /// </summary>
    /// <param name="branch">The <see cref="BranchDescriptor"/>.</param>
    /// <returns>The <see cref="BsonDocument"/>.</returns>
    internal static BsonDocument Encode(BranchDescriptor branch) => new()
    {
        { "_id", Id(branch.Name, branch.Id) },
        { NameKeyField, NameKey(branch.Name) },
        { "name", branch.Name.Value },
        { "branchId", branch.Id.Value },
        { "kind", (int)branch.Kind },
        { "origin", branch.Origin.Value },
        { "forkPoint", new BsonInt64(unchecked((long)branch.ForkPoint.Value)) },
        { "mainForkPoint", new BsonInt64(unchecked((long)branch.MainForkPoint.Value)) },
        { "tags", new BsonArray(branch.Tags) },
        { "leaseDuration", branch.Lease is null ? BsonNull.Value : new BsonInt64(branch.Lease.Duration.Ticks) },
        { "leaseGracePeriod", branch.Lease is null ? BsonNull.Value : new BsonInt64(branch.Lease.GracePeriod.Ticks) },
        { StatusField, (int)branch.Status },
        { "suffix", branch.Suffix.Value },
        { "started", Timestamp(branch.Started) },
        { "leaseExpires", Timestamp(branch.LeaseExpires) },
        { LastChangedField, Timestamp(branch.LastChanged) },
        { "allowMerge", branch.AllowMerge },
        { StorageRemovalPendingField, branch.StorageRemovalPending }
    };

    /// <summary>
    /// Decode an entry.
    /// </summary>
    /// <param name="document">The <see cref="BsonDocument"/>.</param>
    /// <returns>The <see cref="BranchDescriptor"/>.</returns>
    internal static BranchDescriptor Decode(BsonDocument document) => new(
        document["name"].AsString,
        document["branchId"].AsString,
        (BranchKind)document["kind"].AsInt32,
        document["origin"].AsString,
        new EventSequenceNumber(unchecked((ulong)document["forkPoint"].AsInt64)),
        [.. document["tags"].AsBsonArray.Select(tag => tag.AsString)],
        LeaseOf(document),
        (BranchStatus)document[StatusField].AsInt32,
        new BranchSuffix(document["suffix"].AsString),
        ReadTimestamp(document["started"])!.Value,
        ReadTimestamp(document["leaseExpires"]),
        ReadTimestamp(document[LastChangedField])!.Value,
        document["allowMerge"].AsBoolean)
    {
        MainForkPoint = document.TryGetValue("mainForkPoint", out var mainForkPoint)
            ? new EventSequenceNumber(unchecked((ulong)mainForkPoint.AsInt64))
            : EventSequenceNumber.Unavailable,
        StorageRemovalPending = document.TryGetValue(StorageRemovalPendingField, out var pending) && pending.AsBoolean
    };

    /// <summary>
    /// Encode a timestamp using the catalog document's stored format.
    /// </summary>
    /// <param name="value">The timestamp, if present.</param>
    /// <returns>The encoded timestamp or BSON null.</returns>
    internal static BsonValue Timestamp(DateTimeOffset? value) => value is { } time ? new BsonString(time.ToString("O", CultureInfo.InvariantCulture)) : BsonNull.Value;

    static BranchLease? LeaseOf(BsonDocument document) =>
        document["leaseDuration"].IsBsonNull
            ? null
            : new BranchLease(TimeSpan.FromTicks(document["leaseDuration"].AsInt64), TimeSpan.FromTicks(document["leaseGracePeriod"].AsInt64));

    static DateTimeOffset? ReadTimestamp(BsonValue value) => value.IsBsonNull ? null : DateTimeOffset.Parse(value.AsString, CultureInfo.InvariantCulture, DateTimeStyles.None);
}
