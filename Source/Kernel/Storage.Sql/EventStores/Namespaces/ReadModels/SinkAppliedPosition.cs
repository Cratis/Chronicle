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
/// <param name="PartitionKey">The digest of the partition.</param>
/// <param name="ReadModel">The read model identifier, for whoever inspects the table.</param>
/// <param name="Partition">The partition, for whoever inspects the table.</param>
/// <param name="EventSequenceNumber">The sequence number of the last applied event, stored with its bits kept.</param>
internal record SinkAppliedPosition(string ReadModelKey, string PartitionKey, string ReadModel, string Partition, long EventSequenceNumber)
{
    /// <summary>
    /// Gets the digest used as a key for a value.
    /// </summary>
    /// <param name="value">The value to digest.</param>
    /// <returns>The upper-case hexadecimal SHA-256 of the value.</returns>
    public static string Digest(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
