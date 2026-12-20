// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;

/// <summary>
/// The last sequence applied for an incoming partition of a SQL read model.
/// </summary>
/// <param name="ReadModel">The read-model container name.</param>
/// <param name="PartitionHash">The fixed-width digest used by the primary key.</param>
/// <param name="Partition">The complete partition key, retained for diagnostics.</param>
/// <param name="SequenceNumber">The sequence number encoded in signed sort order.</param>
internal sealed record SinkAppliedPartition(string ReadModel, string PartitionHash, string Partition, long SequenceNumber)
{
    static readonly UTF8Encoding _utf8 = new(false, throwOnInvalidBytes: true);

    /// <summary>
    /// Hashes the full partition key without imposing a length limit on it.
    /// </summary>
    /// <param name="partition">The full partition key.</param>
    /// <returns>The SHA-256 digest in hexadecimal.</returns>
    internal static string Hash(string partition) => Convert.ToHexString(SHA256.HashData(_utf8.GetBytes(partition)));

    /// <summary>
    /// Translates unsigned event positions to signed SQL bigint without changing their order.
    /// </summary>
    /// <param name="sequenceNumber">The unsigned event sequence number.</param>
    /// <returns>The stored position.</returns>
    internal static long OrderedPosition(ulong sequenceNumber) => unchecked((long)(sequenceNumber ^ (1UL << 63)));
}
