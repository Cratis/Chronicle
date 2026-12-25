// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;

/// <summary>
/// The last event applied to a read model for one partition, written in the transaction of the read model write itself so that
/// an event delivered again is recognised and not written twice.
/// </summary>
/// <param name="ReadModelKey">The digest of the read model identifier. Digests keep the key short enough for every provider's index limits.</param>
/// <param name="PartitionKey">The destination prefix followed by the digest of the partition. Rows from releases before positions
/// belonged to a destination hold the digest of the partition alone, and are never matched by a prefix.</param>
/// <param name="ReadModel">The read model identifier, for whoever inspects the table.</param>
/// <param name="Partition">The partition, for whoever inspects the table.</param>
/// <param name="EventSequenceNumber">The sequence number of the last applied event, stored with its bits kept.</param>
internal record SinkAppliedPosition(string ReadModelKey, string PartitionKey, string ReadModel, string Partition, long EventSequenceNumber)
{
    /// <summary>
    /// The first character of a key holding a destination. A digest never contains it, so older rows can be told apart.
    /// </summary>
    public const string DestinationMarker = "@";

    /// <summary>
    /// Gets the digest used as a key for a value.
    /// </summary>
    /// <param name="value">The value to digest.</param>
    /// <returns>The upper-case hexadecimal SHA-256 of the value.</returns>
    public static string Digest(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    /// <summary>
    /// Gets what every key of one destination starts with.
    /// </summary>
    /// <param name="eventStore">The event store the read model belongs to.</param>
    /// <param name="namespace">The namespace the read model belongs to.</param>
    /// <param name="table">The table name as the database stores it.</param>
    /// <returns>The prefix, 32 characters long.</returns>
    public static string DestinationPrefix(string eventStore, string @namespace, string table) =>
        $"{DestinationMarker}{Digest($"{eventStore}\n{@namespace}\n{table}")[..31]}";

    /// <summary>
    /// Gets the key of a partition in a destination.
    /// </summary>
    /// <param name="destinationPrefix">The <see cref="DestinationPrefix"/> of the destination.</param>
    /// <param name="partition">The partition.</param>
    /// <returns>The key, 64 characters long.</returns>
    public static string PartitionKeyIn(string destinationPrefix, string partition) => $"{destinationPrefix}{Digest(partition)[..32]}";
}
