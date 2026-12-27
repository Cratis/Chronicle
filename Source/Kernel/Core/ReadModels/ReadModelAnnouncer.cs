// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Projections;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Logging;
using Polly.Registry;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Represents an implementation of <see cref="IReadModelAnnouncer"/>.
/// </summary>
/// <remarks>
/// A server is told by registering the projections targeting the read models with its projections service once more. That reads
/// the current read model definitions, drops what was compiled for the former ones and announces the definitions on that server,
/// also when no projection targets the read models - a reducer may.
/// </remarks>
/// <param name="grainFactory">The <see cref="IGrainFactory"/>.</param>
/// <param name="services">The <see cref="IProjectionsServiceOnSilo"/> for reaching the projections service of a server.</param>
/// <param name="resiliencePipelineProvider">The <see cref="ResiliencePipelineProvider{TKey}"/>.</param>
/// <param name="logger">The <see cref="ILogger"/>.</param>
[Singleton]
public class ReadModelAnnouncer(
    IGrainFactory grainFactory,
    IProjectionsServiceOnSilo services,
    ResiliencePipelineProvider<string> resiliencePipelineProvider,
    ILogger<ReadModelAnnouncer> logger) : IReadModelAnnouncer
{
    /// <inheritdoc/>
    public async Task<IEnumerable<UnansweredAnnouncement>> Announce(EventStoreName eventStore, IEnumerable<ReadModelIdentifier> readModels)
    {
        var changed = readModels.ToHashSet();
        var hosts = await grainFactory.GetGrain<IManagementGrain>(1).GetHosts(true);
        var projections = await grainFactory.GetGrain<IProjectionsManager>(eventStore).GetProjectionDefinitions();
        var targeting = projections.Where(_ => changed.Contains(_.ReadModel)).ToList();
        var answers = await Task.WhenAll(hosts.Keys.Select(silo => AnnounceTo(silo, eventStore, targeting)));
        return answers.OfType<UnansweredAnnouncement>().ToArray();
    }

    async Task<UnansweredAnnouncement?> AnnounceTo(SiloAddress silo, EventStoreName eventStore, List<ProjectionDefinition> projections)
    {
        try
        {
            var pipeline = resiliencePipelineProvider.GetPipeline(ProjectionsServiceClient.ResiliencePipelineKey);
            var result = await pipeline.ExecuteAsync(async _ => await services.Get(silo).Register(eventStore, projections));
            if (result.TryGetError(out var error))
            {
                // The server knows the new definitions. A projection that does not fit its read model is reported where it is registered.
                logger.ProjectionsDoNotFitTheirReadModels(silo.ToString(), eventStore, string.Join(", ", error.Failures.Keys.Select(_ => _.Value)));
            }

            return null;
        }
#pragma warning disable CA1031 // One server that cannot be reached must neither hide the answers of the others nor fail the registration.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            return new(silo.ToString(), exception);
        }
    }
}
