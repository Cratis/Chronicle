// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.ReadModels;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections;

public partial class ProjectionsManager
{
    readonly HashSet<(ReadModelIdentifier ReadModel, string Property)> _reportedJoinsWithoutIndex = [];

    /// <summary>
    /// Warns about joins that have to read a whole container of times of day kept as text.
    /// </summary>
    /// <param name="definitions">The registered definitions, changed or not, because the read model may be what changed.</param>
    /// <returns>Awaitable task.</returns>
    async Task ReportJoinsWithoutIndex(IEnumerable<ProjectionDefinition> definitions)
    {
        if (!logger.IsEnabled(LogLevel.Warning)) return;

        var joining = definitions.Where(definition => definition.IsActive && JoinedProperties.HasJoins(definition)).ToArray();
        if (joining.Length == 0) return;

        var asText = (await GrainFactory.GetGrain<IReadModelsManager>(_eventStoreName).GetDefinitions())
            .Where(readModel => readModel.TimesOfDay == TimeOfDayFormat.Text && readModel.Sink.Type == WellKnownSinkTypes.MongoDB)
            .ToDictionary(readModel => readModel.Identifier);
        foreach (var definition in joining)
        {
            if (!asText.TryGetValue(definition.ReadModel, out var readModel)) continue;

            foreach (var property in JoinedProperties.WithoutIndex(definition, readModel).Where(property => _reportedJoinsWithoutIndex.Add((readModel.Identifier, property))))
            {
                logger.JoinReadsWholeContainer(_eventStoreName, readModel.Identifier, property);
            }
        }
    }
}
