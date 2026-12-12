// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Sinks.Overlays;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents an implementation of <see cref="IBranchStorageRemover"/>.
/// </summary>
/// <param name="storage">The <see cref="IStorage"/> holding the read models of the rehearsal or branch.</param>
/// <param name="namespaceRemover">The <see cref="INamespaceRemover"/> deleting the event store data of the rehearsal or branch.</param>
/// <param name="logger">The <see cref="ILogger"/> for logging.</param>
/// <remarks>
/// A rehearsal or branch has no database of its own, so removing its namespace drops its suffixed collections and
/// tables in the database of the namespace it belongs to, never that database.
/// </remarks>
public class BranchStorageRemover(IStorage storage, INamespaceRemover namespaceRemover, ILogger<BranchStorageRemover> logger) : IBranchStorageRemover
{
    /// <inheritdoc/>
    public async Task Remove(EventStoreName eventStore, BranchScope scope)
    {
        try
        {
            await namespaceRemover.Remove(eventStore, scope.ScopedNamespace);
        }
        catch (Exception exception)
        {
            logger.FailedRemovingEvents(exception, scope.ScopedNamespace.Value);
        }

        var eventStoreStorage = storage.GetEventStore(eventStore);
        var @namespace = eventStoreStorage.GetNamespace(scope.Namespace);
        foreach (var readModel in await eventStoreStorage.ReadModels.GetAll())
        {
            try
            {
                var container = new Concepts.ReadModels.ReadModelContainerName(scope.Suffix.Apply(readModel.ContainerName.Value));
                var sink = await @namespace.Sinks.GetWithoutProvisioning(readModel with { ContainerName = container });
                await sink.Remove(container);
                await new OverlayTombstones(@namespace.BranchTombstones, scope.Suffix, readModel.ContainerName).Clear();
            }
            catch (Exception exception)
            {
                logger.FailedRemovingReadModel(exception, readModel.ContainerName.Value, scope.ScopedNamespace.Value);
            }
        }
    }
}
