// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents an implementation of <see cref="IBranchStorageRemover"/>.
/// </summary>
/// <param name="storage">The <see cref="IStorage"/> holding the read models of the rehearsal or branch.</param>
/// <param name="namespaceRemover">The <see cref="INamespaceRemover"/> deleting the event store data of the rehearsal or branch.</param>
/// <param name="logger">The <see cref="ILogger"/> for logging.</param>
/// <remarks>
/// Removing a rehearsal's namespace drops the event store database it has of its own, including what branches of the
/// rehearsal kept in it. A branch has no database of its own, so removing its namespace drops its suffixed collections and
/// tables in its origin's event store database, never that database. Both keep their tombstones there too, so they go
/// with it. Read models of both are suffixed containers in the namespace's read model database, removed one by one.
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
            }
            catch (Exception exception)
            {
                logger.FailedRemovingReadModel(exception, readModel.ContainerName.Value, scope.ScopedNamespace.Value);
            }
        }
    }
}
