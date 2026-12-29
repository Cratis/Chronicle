// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Events.Constraints;

/// <summary>
/// Defines the storage of the constraint index rebuilds an event store owes.
/// </summary>
/// <remarks>
/// The absence of an obligation means only that no rebuild is known to be owed. It does not mean that an index is current.
/// </remarks>
public interface IConstraintReindexObligationStorage
{
    /// <summary>
    /// Gets every obligation of the event store.
    /// </summary>
    /// <returns>The <see cref="ConstraintReindexObligation"/> records.</returns>
    Task<IReadOnlyCollection<ConstraintReindexObligation>> GetAll();

    /// <summary>
    /// Saves an obligation atomically, replacing all content of the obligation that has the same identifier.
    /// </summary>
    /// <param name="obligation">The <see cref="ConstraintReindexObligation"/> to save.</param>
    /// <returns>Awaitable task.</returns>
    Task Save(ConstraintReindexObligation obligation);

    /// <summary>
    /// Removes an obligation. Does nothing when there is none with the identifier.
    /// </summary>
    /// <param name="id">The <see cref="ConstraintReindexObligationId"/> of the obligation to remove.</param>
    /// <returns>Awaitable task.</returns>
    Task Remove(ConstraintReindexObligationId id);
}
