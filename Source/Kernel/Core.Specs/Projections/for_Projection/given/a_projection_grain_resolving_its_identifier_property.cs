// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.ReadModels;

namespace Cratis.Chronicle.Projections.for_Projection.given;

public class a_projection_grain_resolving_its_identifier_property : a_projection_grain_with_a_versioned_definition
{
    protected static ReadModelDefinition ReadModelWith(string readModel, string propertyName) => new(
        readModel,
        "the-container",
        "The",
        ReadModelOwner.Client,
        ReadModelSource.Code,
        ReadModelObserverType.Projection,
        ReadModelObserverIdentifier.Unspecified,
        SinkDefinition.None,
        new Dictionary<ReadModelGeneration, JsonSchema>
        {
            [ReadModelGeneration.First] = JsonSchema.FromJson("{\"type\":\"object\",\"properties\":{\"" + propertyName + "\":{\"type\":\"string\"}}}")
        },
        []);

    protected string IdentifierPropertyName => (string)typeof(Projection)
        .GetField("_identifierPropertyName", BindingFlags.Instance | BindingFlags.NonPublic)!
        .GetValue(_grain)!;

    protected IReadModelDefinitionsStorage ReadModels => _storage.GetEventStore(Arg.Any<EventStoreName>()).ReadModels;
}
