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
    protected static ReadModelDefinition ReadModelWith(string readModel, params string[] propertyNames) =>
        ReadModelWithGenerations(readModel, (ReadModelGeneration.First, propertyNames));

    protected static ReadModelDefinition ReadModelWithGenerations(string readModel, params (ReadModelGeneration Generation, string[] PropertyNames)[] generations) => new(
        readModel,
        "the-container",
        "The",
        ReadModelOwner.Client,
        ReadModelSource.Code,
        ReadModelObserverType.Projection,
        ReadModelObserverIdentifier.Unspecified,
        SinkDefinition.None,
        generations.ToDictionary(
            generation => generation.Generation,
            generation => JsonSchema.FromJson("{\"type\":\"object\",\"properties\":{" + string.Join(',', generation.PropertyNames.Select(name => $"\"{name}\":{{\"type\":\"string\"}}")) + "}}")),
        []);

    protected string IdentifierPropertyName => (string)typeof(Projection)
        .GetField("_identifierPropertyName", BindingFlags.Instance | BindingFlags.NonPublic)!
        .GetValue(_grain)!;

    protected IReadModelDefinitionsStorage ReadModels => _storage.GetEventStore(Arg.Any<EventStoreName>()).ReadModels;
}
