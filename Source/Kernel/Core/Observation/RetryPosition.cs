// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Observation;

/// <summary>The position captured before a retry step first delivers to a read model.</summary>
/// <param name="Destination">The destination the read resolved, or null when the position is unknown.</param>
/// <param name="Position">The last handled event, or null when there was no row or the position is unknown.</param>
internal record RetryPosition(string? Destination, EventSequenceNumber? Position)
{
    internal Key? Partition { get; init; }

    internal static string DestinationOf(ReadModelDefinition readModel, ProjectionScope scope = ProjectionScope.Namespaced, string? projectionFingerprint = null) =>
        JsonSerializer.Serialize(new[]
        {
            projectionFingerprint, scope.ToString(), readModel.Identifier.Value, readModel.ContainerName.Value, readModel.Sink.Name.Value,
            readModel.Sink.Configuration.Value.ToString(), readModel.Sink.Type.Value, readModel.LatestGeneration.Value.ToString(CultureInfo.InvariantCulture)
        });
}
