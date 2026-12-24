// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;

/// <summary>
/// Records a committed replay promotion independently of table existence or identifier truncation.
/// </summary>
/// <param name="Id">The fixed-size lookup key for the full logical names.</param>
/// <param name="ContainerName">The logical read model container name, or the physical table name for a table claim.</param>
/// <param name="RevertContainerName">The logical backup name, or a reserved label for a job completion or table claim.</param>
/// <param name="BackupTableName">The physical table this row protects, or null when it owns no table.</param>
internal record ReplayPromotion(string Id, string ContainerName, string RevertContainerName, string? BackupTableName)
{
    /// <summary>
    /// Prefix of job completion labels. Control characters are not valid in read model container names.
    /// </summary>
    internal const string JobCompletionPrefix = "\u001Freplay-job:";

    /// <summary>Prefix of table claim labels, which cannot be logical container names.</summary>
    internal const string TableClaimPrefix = "\u001Fread-model-table:";

    /// <summary>
    /// Gets an identifier without truncating either logical name. The full names are also stored as values.
    /// </summary>
    /// <param name="containerName">The logical read model container name.</param>
    /// <param name="revertContainerName">The logical backup name, including the replay's timestamp and GUID.</param>
    /// <returns>The lookup key.</returns>
    public static string IdentifierFor(string containerName, string revertContainerName) =>
        HashIdentifier(containerName, revertContainerName);

    /// <summary>
    /// Creates a marker for the job, regardless of which silo's revert name won the promotion.
    /// </summary>
    /// <param name="containerName">The logical read model container name.</param>
    /// <param name="jobId">The replay job identifier shared by all silos.</param>
    /// <returns>A marker that will not be affected by pruning the replay's backup.</returns>
    internal static ReplayPromotion JobCompletionFor(string containerName, Guid jobId)
    {
        var job = jobId.ToString("N");

        // The job key encodes three values; the legacy revert key always encodes two.
        return new(HashIdentifier(JobCompletionPrefix, containerName, job), containerName, $"{JobCompletionPrefix}{job}", null);
    }

    /// <summary>Claims a physical table an earlier release might mistake for a replay backup.</summary>
    /// <param name="table">The physical table name.</param>
    /// <returns>A claim independent of the logical containers using the table.</returns>
    internal static ReplayPromotion TableClaimFor(string table) =>
        new(HashIdentifier(TableClaimPrefix, table, string.Empty), table, TableClaimPrefix, table);

    static string HashIdentifier(params string[] parts) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(parts))));
}
