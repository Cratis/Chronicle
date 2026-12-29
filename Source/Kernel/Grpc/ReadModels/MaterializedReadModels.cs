// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Services.ReadModels;

/// <summary>
/// Represents an implementation of <see cref="IMaterializedReadModels"/>.
/// </summary>
/// <param name="grainFactory">The grain factory.</param>
/// <param name="readBindings">The bindings for resolving materialized read destinations.</param>
/// <param name="complianceHelper">The <see cref="IReadModelsCompliance"/> for decrypting compliance and security fields.</param>
/// <param name="logger">The <see cref="ILogger{T}"/> for logging.</param>
/// <param name="namespaceCasing">The namespace casing resolver.</param>
internal sealed class MaterializedReadModels(
    IGrainFactory grainFactory,
    IReadModelReadBindings readBindings,
    IReadModelsCompliance complianceHelper,
    ILogger<MaterializedReadModels> logger,
    INamespaceCasing namespaceCasing) : IMaterializedReadModels
{
    /// <inheritdoc/>
    public async Task<GetInstancesResponse> GetInstances(GetInstancesRequest request, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(request.EventStore, request.Namespace, request.ReadModel, request.Occurrence), StoreAccess.Read);
        request.Namespace = (await namespaceCasing.Canonicalize(request.EventStore, request.Namespace)).Value;
        var readModel = grainFactory.GetReadModel(request.ReadModel, request.EventStore);
        var definition = await readModel.GetKnownDefinition(request.ReadModel);
        var occurrence = string.IsNullOrEmpty(request.Occurrence) ? null : (ReadModelContainerName)request.Occurrence;
        var binding = await readBindings.ResolveOrReject(grainFactory, request.EventStore, request.Namespace, definition, occurrence);
        var skip = Math.Max(0, request.Page * request.PageSize);

        var (instances, totalCount) = await RetryLater.ReadPrimary(() => binding.GetInstances(skip, request.PageSize));

        var schema = definition.GetSchemaForLatestGeneration();
        var releasedInstances = await complianceHelper.Release(
            request.EventStore,
            request.Namespace,
            schema,
            instances);

        var instancesAsJson = releasedInstances.Select(instance => ReleasedClientValues.Serialize(instance.WithoutInitializationState(schema), schema)).ToList();
        binding.Lease.Check();
        return new()
        {
            Instances = instancesAsJson,
            TotalCount = totalCount,
            Page = request.Page,
            PageSize = request.PageSize
        };
    }

    /// <inheritdoc/>
    public IObservable<ObserveInstancesResponse> ObserveInstances(ObserveInstancesRequest request, CallContext context = default)
    {
        return SystemStoreGuard.Ensure(context, new(request.EventStore, request.Namespace, request.ReadModel, request.Occurrence), StoreAccess.Read, () => ObserveGuardedInstances(request))
            .TakeUntil(context.CancellationToken);
    }

    IObservable<ObserveInstancesResponse> ObserveGuardedInstances(ObserveInstancesRequest request)
    {
        return Observable.FromAsync(async () =>
        {
            request.Namespace = (await namespaceCasing.Canonicalize(request.EventStore, request.Namespace)).Value;
            var readModel = grainFactory.GetReadModel(request.ReadModel, request.EventStore);
            var definition = await readModel.GetKnownDefinition(request.ReadModel);
            var occurrence = string.IsNullOrEmpty(request.Occurrence) ? null : (ReadModelContainerName)request.Occurrence;
            var binding = await readBindings.ResolveOrReject(grainFactory, request.EventStore, request.Namespace, definition, occurrence);
            var skip = Math.Max(0, request.Page * request.PageSize);

            var schema = definition.GetSchemaForLatestGeneration();
            return (binding, skip, schema);
        })

        // Pages are released and counted one at a time and in order, so a slower earlier page can never overtake a
        // later one. Only the latest page is kept waiting while one is being processed: under sustained writes the
        // sink emits faster than a slow client or release can drain, and every page queued would cost a release, a
        // count and a page read to deliver a snapshot that a newer one has already replaced.
        .SelectMany(state =>
            state.binding.Guard(state.binding.ObserveInstances(state.skip, request.PageSize)
                .SelectLatestSequentially(
                    instances => state.binding.ForObservation<ObserveInstancesResponse?>(async () =>
                    {
                        var releasedInstances = await complianceHelper.Release(
                            request.EventStore,
                            request.Namespace,
                            state.schema,
                            instances);

                        var instancesAsJson = releasedInstances.Select(instance => ReleasedClientValues.Serialize(instance.WithoutInitializationState(state.schema), state.schema)).ToList();
                        try
                        {
                            var (_, totalCount) = await state.binding.GetInstances(state.skip, request.PageSize);
                            return new ObserveInstancesResponse
                            {
                                Instances = instancesAsJson,
                                TotalCount = (int)totalCount,
                                Page = request.Page,
                                PageSize = request.PageSize
                            };
                        }
                        catch (ReadModelPrimaryIsChanging)
                        {
                            // As with the observed page itself, wait for the next change rather than emitting an ambiguous result.
                            return null;
                        }
                    }),
                    logger)
                .Where(response => response is not null)
                .Select(response => response!)));
    }
}
