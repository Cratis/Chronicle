// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Orleans.CodeGeneration;
using Orleans.Concurrency;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Defines the manager for managing read models.
/// </summary>
[Version(1)]
public interface IReadModelsManager : IGrainWithStringKey
{
    /// <summary>
    /// Ensure the existence of the read models manager.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Activation only: does not inspect registration state or promise registration completion.
    /// May run while registration awaits storage without exposing partially registered definitions.
    /// </remarks>
    [AlwaysInterleave]
    Task Ensure();

    /// <summary>
    /// Check whether a batch has already been fully reconciled.
    /// </summary>
    /// <param name="definitions">Collection of read model definitions to check.</param>
    /// <returns>
    /// True only when every definition matches one whose registration completed in this activation, the namespace set is unchanged
    /// and every destination is still readable.
    /// False means to call <see cref="Register"/>, not that the definitions have changed.
    /// </returns>
    /// <remarks>
    /// This check never mutates state. It throws the same refusal as <see cref="Register"/> when a destination is no longer readable.
    /// A true result for the state before an in-flight <see cref="Register"/> is linearized before that registration.
    /// </remarks>
    [AlwaysInterleave]
    Task<bool> IsUnchanged(IEnumerable<ReadModelDefinition> definitions);

    /// <summary>
    /// Register a collection of read model definitions.
    /// </summary>
    /// <param name="definitions">Collection of read model definitions to register.</param>
    /// <returns>Awaitable task.</returns>
    Task Register(IEnumerable<ReadModelDefinition> definitions);

    /// <summary>
    /// Register a single read model definition.
    /// </summary>
    /// <param name="definition">The read model definition to register.</param>
    /// <returns>Awaitable task.</returns>
    Task RegisterSingle(ReadModelDefinition definition);

    /// <summary>
    /// Update a read model definition.
    /// </summary>
    /// <param name="definition">The read model definition to update.</param>
    /// <returns>Awaitable task.</returns>
    Task UpdateDefinition(ReadModelDefinition definition);

    /// <summary>
    /// Get the last committed set of read model definitions without waiting for an ongoing registration.
    /// </summary>
    /// <returns>Collection of <see cref="ReadModelDefinition"/>.</returns>
    [AlwaysInterleave]
    Task<IEnumerable<ReadModelDefinition>> GetDefinitions();
}
