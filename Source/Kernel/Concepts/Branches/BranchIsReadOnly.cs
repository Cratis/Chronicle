// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The exception that is thrown when events are appended to a branch that has expired or ended.
/// </summary>
public class BranchIsReadOnly : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BranchIsReadOnly"/> class.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <param name="id">The <see cref="BranchId"/>.</param>
    /// <param name="status">The <see cref="BranchStatus"/> it has.</param>
    public BranchIsReadOnly(BranchName name, BranchId id, BranchStatus status)
        : this($"Branch '{name}' with id '{id}' is {status} and read-only. Renew its lease to write to it again.")
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BranchIsReadOnly"/> class with the reason writes are refused.
    /// </summary>
    /// <param name="message">The reason writes are refused.</param>
    protected BranchIsReadOnly(string message)
        : base(message)
    {
    }
}
