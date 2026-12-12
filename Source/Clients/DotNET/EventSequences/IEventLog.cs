// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Defines a specialized version of an <see cref="IEventSequence"/> that is for the event log.
/// </summary>
public interface IEventLog : IEventSequence
{
    /// <summary>
    /// Start a branch of the event log: a snapshot of it at this point that the application can work in and later merge or
    /// discard. The branch covers every event sequence of the namespace, not only the event log.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>, a classifier shared by branches of the same kind.</param>
    /// <param name="id">The <see cref="BranchId"/> identifying this branch among those with the name.</param>
    /// <param name="lease">The <see cref="BranchLease"/> the branch lives by; required.</param>
    /// <param name="tags">Optional tags to find the branch by.</param>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns>The started <see cref="IBranch"/>.</returns>
    /// <exception cref="BranchesNotSupported">The event log does not support branches.</exception>
    Task<IBranch> Branch(BranchName name, BranchId id, BranchLease lease, IEnumerable<string>? tags = default, CancellationToken cancellationToken = default) =>
        throw new BranchesNotSupported(GetType());
}
