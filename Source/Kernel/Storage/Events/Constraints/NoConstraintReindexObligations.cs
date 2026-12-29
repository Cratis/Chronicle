// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Events.Constraints;

/// <summary>
/// Represents an <see cref="IConstraintReindexObligationStorage"/> that keeps nothing, for providers that do not store obligations.
/// </summary>
/// <remarks>
/// With a provider that uses it, a rebuild that is owed when the kernel stops is lost.
/// </remarks>
public sealed class NoConstraintReindexObligations : IConstraintReindexObligationStorage
{
    /// <summary>
    /// Gets the shared stateless instance.
    /// </summary>
    public static readonly NoConstraintReindexObligations Instance = new();

    /// <inheritdoc/>
    public Task<IReadOnlyCollection<ConstraintReindexObligation>> GetAll() => Task.FromResult<IReadOnlyCollection<ConstraintReindexObligation>>([]);

    /// <inheritdoc/>
    public Task Save(ConstraintReindexObligation obligation) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task Remove(ConstraintReindexObligationId id) => Task.CompletedTask;
}
