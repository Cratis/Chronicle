// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Converts between <see cref="BranchDescriptor"/> and <see cref="BranchInformation"/>.
/// </summary>
internal static class BranchInformationConverters
{
    /// <summary>
    /// Convert a catalog entry to what clients see.
    /// </summary>
    /// <param name="branch">The <see cref="BranchDescriptor"/>.</param>
    /// <param name="namespace">The <see cref="Concepts.EventStoreNamespaceName"/> the entry belongs to.</param>
    /// <returns>The <see cref="BranchInformation"/>.</returns>
    internal static BranchInformation ToBranchInformation(BranchDescriptor branch, Concepts.EventStoreNamespaceName @namespace) => new(
        branch.Name.Value,
        branch.Id.Value,
        branch.Kind,
        branch.Origin.Value,
        branch.ForkPoint.Value,
        [.. branch.Tags],
        branch.Lease?.Duration ?? TimeSpan.Zero,
        branch.Lease?.GracePeriod ?? TimeSpan.Zero,
        branch.Status,
        branch.Suffix.Value,
        branch.Started,
        branch.LeaseExpires ?? DateTimeOffset.MaxValue,
        branch.LastChanged,
        branch.AllowMerge,
        BranchScope.For(@namespace, branch).ScopedNamespace.Value);
}
