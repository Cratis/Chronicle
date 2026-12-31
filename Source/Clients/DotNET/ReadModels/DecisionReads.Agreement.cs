// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Events;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.ReadModels;

public sealed partial class DecisionReads
{
    readonly ConcurrentDictionary<(Type Type, bool StreamScoped), Lazy<Task>> _agreements = new();

    static IEnumerable<string> GetAgreementDifferences(ReadModelDefinition model, ProjectionDefinition kernel, ProjectionDefinition client, EventType[] types)
    {
        if (model.ObserverIdentifier != client.Identifier) yield return nameof(model.ObserverIdentifier);
        if (model.ObserverType != ReadModelObserverType.Projection) yield return nameof(model.ObserverType);
        if (kernel.ReadModel != client.ReadModel) yield return nameof(kernel.ReadModel);
        if (kernel.EventSequenceId != client.EventSequenceId) yield return nameof(kernel.EventSequenceId);
        if (kernel.GenerationDelivery != client.GenerationDelivery) yield return nameof(kernel.GenerationDelivery);
        if (kernel.IsVariant != client.IsVariant) yield return nameof(kernel.IsVariant);
        if (kernel.SubscribesToAllEvents != client.SubscribesToAllEvents) yield return nameof(kernel.SubscribesToAllEvents);
        if ((kernel.Join?.Count ?? 0) != (client.Join?.Count ?? 0)) yield return nameof(kernel.Join);
        if ((kernel.RemovedWithJoin?.Count ?? 0) != (client.RemovedWithJoin?.Count ?? 0)) yield return nameof(kernel.RemovedWithJoin);
        foreach (var difference in CompareHierarchy(kernel.Children, client.Children, nameof(kernel.Children))
            .Concat(CompareHierarchy(kernel.Nested, client.Nested, nameof(kernel.Nested))))
        {
            yield return difference;
        }
        if (HasHierarchy(client))
        {
            if (kernel.Graph is not null) yield return nameof(kernel.Graph);
            if ((kernel.All?.Properties?.Count ?? 0) != (client.All?.Properties?.Count ?? 0)) yield return "All.Properties";
        }
        if ((kernel.FromEvery?.Count ?? 0) != (client.FromEvery?.Count ?? 0)) yield return nameof(kernel.FromEvery);
        if (kernel.FromEventProperty is not null) yield return nameof(kernel.FromEventProperty);
        if (!ContributingTypes(kernel).Select(_ => _.Id).ToHashSet().SetEquals(types.Select(_ => _.Id.Value)))
        {
            yield return "EventTypes";
        }
        if (NormalizeKey(kernel.All?.Key) != NormalizeKey(client.All?.Key)) yield return "All.Key";
        if ((kernel.From?.Count ?? 0) != (client.From?.Count ?? 0) || (kernel.From?.Any(_ =>
            client.From!.FirstOrDefault(pair => pair.Key.Id == _.Key.Id).Value is not { } from ||
            NormalizeKey(_.Value.Key) != NormalizeKey(from.Key) || NormalizeKey(_.Value.ParentKey) != NormalizeKey(from.ParentKey)) ?? false))
        {
            yield return "From event types or key routing";
        }
        if ((kernel.RemovedWith?.Count ?? 0) != (client.RemovedWith?.Count ?? 0) || (kernel.RemovedWith?.Any(_ =>
            client.RemovedWith!.FirstOrDefault(pair => pair.Key.Id == _.Key.Id).Value is not { } removed ||
            NormalizeKey(_.Value.Key) != NormalizeKey(removed.Key) || NormalizeKey(_.Value.ParentKey) != NormalizeKey(removed.ParentKey)) ?? false))
        {
            yield return "RemovedWith event types or key routing";
        }
    }

    static IEnumerable<string> CompareHierarchy(IDictionary<string, ChildrenDefinition>? kernel, IDictionary<string, ChildrenDefinition>? client, string path)
    {
        if ((kernel?.Count ?? 0) != (client?.Count ?? 0) ||
            (client?.Keys.Any(key => kernel?.ContainsKey(key) != true) ?? false))
        {
            yield return path;
            yield break;
        }
        foreach (var (name, expected) in client?.AsEnumerable() ?? [])
        {
            var actual = kernel![name];
            var level = $"{path}[{name}]";
            if (actual.IdentifiedBy != expected.IdentifiedBy) yield return $"{level}.IdentifiedBy";
            if (!RoutesAgree(actual.From, expected.From, from => (from.Key, from.ParentKey))) yield return $"{level}.From";
            if (!RoutesAgree(actual.RemovedWith, expected.RemovedWith, removed => (removed.Key, removed.ParentKey))) yield return $"{level}.RemovedWith";
            if ((actual.Join?.Count ?? 0) != (expected.Join?.Count ?? 0)) yield return $"{level}.Join";
            if ((actual.RemovedWithJoin?.Count ?? 0) != (expected.RemovedWithJoin?.Count ?? 0)) yield return $"{level}.RemovedWithJoin";
            if ((actual.All?.Properties?.Count ?? 0) != (expected.All?.Properties?.Count ?? 0)) yield return $"{level}.All";
            if ((actual.FromEventProperty is null) != (expected.FromEventProperty is null)) yield return $"{level}.FromEventProperty";
            foreach (var difference in CompareHierarchy(actual.Children, expected.Children, $"{level}.Children")
                .Concat(CompareHierarchy(actual.Nested, expected.Nested, $"{level}.Nested")))
            {
                yield return difference;
            }
        }
    }

    static bool RoutesAgree<T>(
        IDictionary<Contracts.Events.EventType, T>? actual,
        IDictionary<Contracts.Events.EventType, T>? expected,
        Func<T, (string? Key, string? ParentKey)> keys)
    {
        IEnumerable<(string Id, string Key, string ParentKey)> Routes(IDictionary<Contracts.Events.EventType, T>? definitions) =>
            (definitions?.AsEnumerable() ?? []).Select(pair =>
            {
                var (key, parentKey) = keys(pair.Value);
                return (pair.Key.Id, Key: NormalizeKey(key), ParentKey: NormalizeKey(parentKey));
            }).OrderBy(route => route.Id, StringComparer.Ordinal)
                .ThenBy(route => route.Key, StringComparer.Ordinal)
                .ThenBy(route => route.ParentKey, StringComparer.Ordinal);

        return Routes(actual).SequenceEqual(Routes(expected));
    }

    static string NormalizeKey(string? key) => string.IsNullOrEmpty(key) ? "$eventSourceId" : key;

    Task ClearAgreements()
    {
        _agreements.Clear();
        return Task.CompletedTask;
    }

    Lazy<Task> CreateAgreement((Type Type, bool StreamScoped) key, ProjectionDefinition definition, EventType[] types)
    {
        Lazy<Task> agreement = null!;
        agreement = new(() => CheckAndRetainAgreement(key, agreement, definition, types));
        return agreement;
    }

    async Task CheckAndRetainAgreement((Type Type, bool StreamScoped) key, Lazy<Task> agreement, ProjectionDefinition definition, EventType[] types)
    {
        try
        {
            try
            {
                await CheckAgreement(key.Type, definition, types);
            }
            catch (DecisionReadRefused)
            {
                // Definitions may have arrived after the first listing. Re-check once, without re-registering them.
                await CheckAgreement(key.Type, definition, types);
            }
        }
        catch
        {
            // The lazy is inserted before it starts, so even synchronous failures are evicted.
            // Remove only this attempt: a lifecycle event may already have installed a newer one.
            ((ICollection<KeyValuePair<(Type, bool), Lazy<Task>>>)_agreements).Remove(new(key, agreement));
            throw;
        }
    }

    async Task CheckAgreement(Type type, ProjectionDefinition client, EventType[] types)
    {
        // The agreement is shared between readers, so no single reader's token may cancel the connect it waits for;
        // each reader observes its own token when it awaits the agreement.
        var services = await ((IChronicleServicesAccessor)_eventStore.Connection).GetServices(CancellationToken.None);
        var context = CallContext.Default;
        var readModels = await services.ReadModels.GetDefinitions(new() { EventStore = _eventStore.Name }, context);
        var matches = readModels.ReadModels.Where(_ => _.Type.Identifier == type.GetReadModelIdentifier()).ToArray();
        var projectionsService = services.Projections;
        var tracker = (_eventStore as EventStore)?.StartupTracker;
        var definitions = await EventStoreStartupTracker.ObserveProjectionReply(
            tracker,
            () => projectionsService.GetAllDefinitions(new() { EventStore = _eventStore.Name }, context));
        var projections = definitions.Where(_ => _.Identifier == client.Identifier).ToArray();
        if (matches.Length == 0 || projections.Length == 0)
        {
            var missing = matches.Length == 0 ? "read-model" : "projection";
            throw new DecisionReadRefused(DecisionReadRefusalReason.DefinitionMissing, type, $"The {missing} definition is missing on the kernel.");
        }
        if (matches.Length != 1 || projections.Length != 1)
        {
            var duplicated = matches.Length != 1 ? "read-model" : "projection";
            throw new DecisionReadRefused(DecisionReadRefusalReason.DefinitionMismatch, type, $"The kernel lists multiple {duplicated} definitions.");
        }
        var differences = GetAgreementDifferences(matches[0], projections[0], client, types).ToArray();
        if (differences.Length != 0)
        {
            throw new DecisionReadRefused(DecisionReadRefusalReason.DefinitionMismatch, type, $"The kernel definition differs in: {string.Join(", ", differences)}.");
        }
    }
}
