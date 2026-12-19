// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Sinks;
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
        var errors = new List<Exception>();
        try
        {
            var eventStoreStorage = storage.GetEventStore(eventStore);
            var @namespace = eventStoreStorage.GetNamespace(scope.Namespace);
            var catalog = @namespace.Branches;
            var pending = (await catalog.GetStorageRemovalPending()).Where(scope.Describes).ToArray();

            await RemoveEvents(eventStore, scope, errors);
            await RemoveReadModels(eventStoreStorage, @namespace, scope, errors);
            if (errors.Count == 0)
            {
                foreach (var entry in pending)
                {
                    await catalog.ClearStorageRemovalPending(entry.Name, entry.Id, entry.LastChanged);
                }
            }
        }
        catch (Exception exception)
        {
            logger.FailedFinishingStorageRemoval(exception, scope.ScopedNamespace.Value);
            errors.Add(exception);
        }

        if (errors.Count > 0)
        {
            throw new BranchStorageRemovalFailed(scope.ScopedNamespace.Value, errors);
        }
    }

    /// <inheritdoc/>
    public async Task<RehearsalDiscardTargets> DiscardRehearsal(EventStoreName eventStore, BranchScope scope, BranchScope[] otherScopes, bool dryRun)
    {
        RehearsalDiscardScope.RequireDryRun(dryRun);
        var scopedNamespace = RehearsalDiscardScope.EnsureSuffixed(scope);
        var eventStoreStorage = storage.GetEventStoreWithoutProvisioning(eventStore);
        var database = await ResolveNamespaceTarget(eventStoreStorage, scope, scopedNamespace, otherScopes);
        await storage.VerifyRehearsalDatabaseOwnership(eventStore, scopedNamespace, database);
        var readModels = (await eventStoreStorage.ReadModels.GetAllWithoutProvisioning()).ToArray();
        var targets = PlanReadModelRemovals(scope, otherScopes, readModels);
        await RefuseRunningObservers(eventStoreStorage, scopedNamespace, scope.Rehearsal!);

        var result = new RehearsalDiscardTargets(
            scopedNamespace.Value,
            database,
            targets.Select(target => target.ContainerName.Value).Distinct().Order(StringComparer.Ordinal).ToArray());
        if (dryRun)
        {
            return result;
        }

        await namespaceRemover.RemoveRehearsal(eventStore, scope);
        if (await eventStoreStorage.NamespaceDataRemains(scopedNamespace))
        {
            throw new UnsafeRehearsalDiscardTarget($"namespace '{scopedNamespace}' still contains data after removal");
        }

        var sinks = eventStoreStorage.GetNamespace(scope.Namespace).Sinks;
        foreach (var target in targets)
        {
            var sink = await sinks.GetWithoutProvisioning(target);
            await sink.RemoveForRehearsalDiscard(target.ContainerName);
        }

        return result;
    }

    static async Task<string?> ResolveNamespaceTarget(
        IEventStoreStorage eventStoreStorage,
        BranchScope scope,
        EventStoreNamespaceName scopedNamespace,
        BranchScope[] otherScopes)
    {
        var otherNamespaces = otherScopes.Select(other => other.ScopedNamespace).ToArray();
        if (otherNamespaces.Any(other => SameName(other.Value, scopedNamespace.Value)))
        {
            throw new RehearsalDiscardTargetCollision(scopedNamespace.Value);
        }

        var database = await eventStoreStorage.GetNamespaceDatabaseName(scopedNamespace, requireRemovable: true);
        var listed = await eventStoreStorage.Namespaces.GetAllWithoutProvisioning();
        if (listed.Any(item => item.Name != scopedNamespace && SameName(item.Name.Value, scopedNamespace.Value)))
        {
            throw new RehearsalDiscardTargetCollision(scopedNamespace.Value);
        }

        var otherDatabases = listed.Select(item => item.Name)
            .Concat(otherNamespaces).Append(scope.Namespace).Append(EventStoreNamespaceName.Default)
            .Distinct().Where(other => !SameName(BranchScope.EventStoreNamespaceOf(other).Value, scopedNamespace.Value));
        if (database is not null)
        {
            foreach (var other in otherDatabases)
            {
                if (SameName(await eventStoreStorage.GetNamespaceDatabaseName(other), database))
                {
                    throw new RehearsalDiscardTargetCollision(database);
                }
            }
        }

        return database;
    }

    static async Task RefuseRunningObservers(IEventStoreStorage eventStoreStorage, EventStoreNamespaceName scopedNamespace, RehearsalName rehearsal)
    {
        if (await eventStoreStorage.HasOwnNamespaceData(scopedNamespace))
        {
            var observers = await eventStoreStorage.GetNamespace(scopedNamespace).Observers.GetAllWithoutProvisioning();
            if (observers.Any(observer => observer.RunningState is ObserverRunningState.Active or ObserverRunningState.Replaying
                    or ObserverRunningState.ChangingDefinition or ObserverRunningState.Initializing))
            {
                throw new RehearsalInUse(rehearsal, "observers are still running");
            }
        }
    }

    static ReadModelDefinition[] PlanReadModelRemovals(BranchScope scope, BranchScope[] otherScopes, ReadModelDefinition[] readModels)
    {
        // A sink can be on a different provider from the event store. Without resolving each sink's
        // engine, use the shortest table identifier limit (PostgreSQL, in UTF-8 bytes).
        const int maxIdentifierBytes = 63;
        var ownedNames = readModels.Select(readModel => readModel.ContainerName.Value)
            .Concat(otherScopes.SelectMany(other => readModels.Select(readModel => other.Suffix.Apply(readModel.ContainerName.Value))))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var shortenedNames = ownedNames.Where(name => Encoding.UTF8.GetByteCount(name) > maxIdentifierBytes)
            .Select(name => ShortenIdentifier(name, maxIdentifierBytes)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var targets = readModels.Where(readModel => SinkConfigurationRules.CanBeNamed(readModel.Sink.Type) &&
                !SinkConfigurationRules.IsGraph(readModel.Sink.Type))
            .Select(readModel => readModel with { ContainerName = new(scope.Suffix.Apply(readModel.ContainerName.Value)) }).ToArray();
        foreach (var target in targets)
        {
            var name = target.ContainerName.Value;
            if (Encoding.UTF8.GetByteCount(name) > maxIdentifierBytes)
            {
                throw new UnsafeRehearsalDiscardTarget($"read model container '{name}' exceeds the 63-byte safe discard limit");
            }

            if (ownedNames.Contains(name) || shortenedNames.Contains(name))
            {
                throw new RehearsalDiscardTargetCollision(name);
            }
        }

        return targets;
    }

    static string ShortenIdentifier(string name, int maxBytes)
    {
        var bytes = 0;
        var length = 0;
        foreach (var rune in name.EnumerateRunes())
        {
            bytes += rune.Utf8SequenceLength;
            if (bytes > maxBytes)
            {
                break;
            }

            length += rune.Utf16SequenceLength;
        }

        return name[..length];
    }

    static bool SameName(string? left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    async Task RemoveEvents(EventStoreName eventStore, BranchScope scope, List<Exception> errors)
    {
        try
        {
            await namespaceRemover.Remove(eventStore, scope.ScopedNamespace);
        }
        catch (Exception exception)
        {
            logger.FailedRemovingEvents(exception, scope.ScopedNamespace.Value);
            errors.Add(exception);
        }
    }

    async Task RemoveReadModels(IEventStoreStorage eventStoreStorage, IEventStoreNamespaceStorage @namespace, BranchScope scope, List<Exception> errors)
    {
        foreach (var readModel in await eventStoreStorage.ReadModels.GetAll())
        {
            try
            {
                var container = new ReadModelContainerName(scope.Suffix.Apply(readModel.ContainerName.Value));
                var sink = await @namespace.Sinks.GetWithoutProvisioning(readModel with { ContainerName = container });
                await sink.Remove(container);
            }
            catch (Exception exception)
            {
                logger.FailedRemovingReadModel(exception, readModel.ContainerName.Value, scope.ScopedNamespace.Value);
                errors.Add(exception);
            }
        }
    }
}
