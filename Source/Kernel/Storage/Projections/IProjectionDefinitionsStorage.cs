// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Projections;

/// <summary>
/// Defines a system for working with <see cref="ProjectionDefinition"/>.
/// </summary>
public interface IProjectionDefinitionsStorage
{
    /// <summary>
    /// Get all <see cref="ProjectionDefinition">definitions</see> registered.
    /// </summary>
    /// <returns>A collection of <see cref="ProjectionDefinition"/>.</returns>
    Task<IEnumerable<ProjectionDefinition>> GetAll();

    /// <summary>
    /// Get definitions targeting a read model or matching its named projection.
    /// </summary>
    /// <param name="readModel">The target read model.</param>
    /// <param name="namedProjection">The named projection, if any.</param>
    /// <returns>The matching projection definitions.</returns>
    Task<IEnumerable<ProjectionDefinition>> GetProducersFor(ReadModelIdentifier readModel, ProjectionId? namedProjection);

    /// <summary>
    /// Check if a <see cref="ProjectionDefinition"/> exists by its <see cref="ProjectionId"/>.
    /// </summary>
    /// <param name="id"><see cref="ProjectionId"/> to check for.</param>
    /// <returns>True if it exists, false if not.</returns>
    Task<bool> Has(ProjectionId id);

    /// <summary>
    /// Get a specific <see cref="ProjectionDefinition"/> by its <see cref="ProjectionId"/>.
    /// </summary>
    /// <param name="id"><see cref="ProjectionId"/> to get for.</param>
    /// <returns><see cref="ProjectionDefinition"/>.</returns>
    Task<ProjectionDefinition> Get(ProjectionId id);

    /// <summary>
    /// Get a specific <see cref="ProjectionDefinition"/> by its <see cref="ProjectionId"/> with one read, or null when it does not exist.
    /// </summary>
    /// <param name="id"><see cref="ProjectionId"/> to get for.</param>
    /// <returns>The <see cref="ProjectionDefinition"/>, or null only when it is confirmed absent. Any other failure throws.</returns>
    /// <remarks>
    /// Storages that do not override this cannot prove what is stored, so callers must take their normal path. Implement it only
    /// when the definition is returned exactly as it round-trips through UTF-8 serialization, as the built-in Mongo and SQL providers do;
    /// a provider that persists strings in another lossless form (raw UTF-16, for example) must not implement it.
    /// The read must be fresh and see the latest committed write (no cache or lagging replica), since an equal result suppresses the save.
    /// </remarks>
    /// <exception cref="NotSupportedException">The storage cannot report its stored definition.</exception>
    Task<ProjectionDefinition?> FindOrDefault(ProjectionId id) => throw new NotSupportedException();

    /// <summary>
    /// Delete a <see cref="ProjectionDefinition"/> by its <see cref="ProjectionId"/>.
    /// </summary>
    /// <param name="id"><see cref="ProjectionId"/> of the <see cref="ProjectionDefinition"/> to delete.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>Recorded registrants are neither read nor changed. Use <see cref="DeleteWithRegistrant"/> to remove the registrant as well.</remarks>
    Task Delete(ProjectionId id);

    /// <summary>
    /// Delete a <see cref="ProjectionDefinition"/> and its recorded registrant by its <see cref="ProjectionId"/>.
    /// </summary>
    /// <param name="id"><see cref="ProjectionId"/> of the <see cref="ProjectionDefinition"/> to delete.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>An interrupted delete can leave the definition without a registrant, but never a registrant without its definition.</remarks>
    Task DeleteWithRegistrant(ProjectionId id);

    /// <summary>
    /// Save a <see cref="ProjectionDefinition"/>.
    /// </summary>
    /// <param name="definition">Definition to save.</param>
    /// <returns>Async task.</returns>
    Task Save(ProjectionDefinition definition);

    /// <summary>
    /// Change only the stored version of a projection definition if its version still matches the expected version.
    /// </summary>
    /// <param name="id">The projection identifier.</param>
    /// <param name="expectedVersion">The version expected in storage.</param>
    /// <param name="version">The version to store.</param>
    /// <returns>True if the version was set or already matched the requested version; false if the definition is missing or has a different version.</returns>
    Task<bool> TrySetVersion(ProjectionId id, string? expectedVersion, string? version);

    /// <summary>
    /// Get the recorded registrant of each projection: the application that last registered it.
    /// </summary>
    /// <returns>The registrant per projection. A projection with no recorded registrant is absent.</returns>
    Task<IReadOnlyDictionary<ProjectionId, string>> GetRegistrants();

    /// <summary>
    /// Record the registrant of projections, replacing any previously recorded registrant.
    /// </summary>
    /// <param name="registrants">The registrant per projection.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>Saving a definition or setting its version leaves its recorded registrant unchanged.</remarks>
    Task SetRegistrants(IReadOnlyDictionary<ProjectionId, string> registrants);

    /// <summary>
    /// Remove all recorded registrants for this event store without changing its projection definitions.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task ClearRegistrants();
}
