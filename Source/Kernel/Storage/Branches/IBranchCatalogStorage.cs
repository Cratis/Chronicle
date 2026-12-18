// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Storage.Branches;

/// <summary>
/// Defines the storage of the branch catalog of a namespace: every rehearsal and branch it has, and had.
/// </summary>
/// <remarks>
/// An entry is identified by its <see cref="BranchName"/> and <see cref="BranchId"/>. Entries are kept after a branch
/// ends, with the status it ended with, so the history of what existed stays visible.
/// </remarks>
public interface IBranchCatalogStorage
{
    /// <summary>
    /// Save an entry, replacing the one with the same name and identifier.
    /// </summary>
    /// <param name="branch">The <see cref="BranchDescriptor"/> to save.</param>
    /// <returns>Awaitable task.</returns>
    Task Save(BranchDescriptor branch);

    /// <summary>
    /// Delete an entry by name and identifier.
    /// </summary>
    /// <param name="name">The branch or rehearsal name.</param>
    /// <param name="id">The identifier.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="NotSupportedException">The provider cannot do this.</exception>
    Task Delete(BranchName name, BranchId id) => throw new NotSupportedException();

    /// <summary>
    /// Get an entry by its name and identifier.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <param name="id">The <see cref="BranchId"/>.</param>
    /// <returns>The <see cref="BranchDescriptor"/>, or <see langword="null"/> if there is none.</returns>
    Task<BranchDescriptor?> Get(BranchName name, BranchId id);

    /// <summary>
    /// Get the entries with a name that are still open: active, expiring or expired.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <returns>The open entries with the name; the name is compared ignoring case.</returns>
    Task<IEnumerable<BranchDescriptor>> GetOpen(BranchName name);

    /// <summary>
    /// Get every entry that is still open: active, expiring or expired.
    /// </summary>
    /// <returns>The open entries.</returns>
    Task<IEnumerable<BranchDescriptor>> GetOpen();

    /// <summary>
    /// Get every entry, including those that have ended.
    /// </summary>
    /// <returns>All entries.</returns>
    Task<IEnumerable<BranchDescriptor>> GetAll();

    /// <summary>
    /// Get the ended entries whose storage still has to be removed.
    /// </summary>
    /// <returns>The entries pending storage removal.</returns>
    Task<IEnumerable<BranchDescriptor>> GetStorageRemovalPending();

    /// <summary>
    /// Clear the storage removal flag of an entry only if its last-changed timestamp still matches, without changing any other fields.
    /// </summary>
    /// <param name="name">The branch or rehearsal name.</param>
    /// <param name="id">The identifier.</param>
    /// <param name="lastChanged">The last-changed timestamp observed before removing the storage.</param>
    /// <returns>Awaitable task.</returns>
    Task ClearStorageRemovalPending(BranchName name, BranchId id, DateTimeOffset lastChanged);

    /// <summary>
    /// Read the existing catalog without creating or migrating its storage.
    /// </summary>
    /// <returns>All entries that already exist.</returns>
    Task<IEnumerable<BranchDescriptor>> GetAllWithoutProvisioning() => GetAll();
}
