// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Projections.Engine.Expressions.EventValues;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Expressions.Keys.for_CompositeKeyExpressionResolver.given;

public class a_resolver : Specification
{
    protected CompositeKeyExpressionResolver _resolver;
    protected IEventValueProviderExpressionResolvers _eventValueProviderResolvers;
    protected IProjection _projection;
    protected ReadModelDefinition _model;

    void Establish()
    {
        _model = new ReadModelDefinition(
            "SomethingId",
            "Something",
            "Something",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema>
            {
                { ReadModelGeneration.First, new JsonSchema() }
            },
            []);

        _projection = Substitute.For<IProjection>().ReleasingEventsAsStored();
        _projection.Identifier.Returns((ProjectionId)Guid.NewGuid().ToString());
        _projection.ReadModel.Returns(_model);
        _eventValueProviderResolvers = Substitute.For<IEventValueProviderExpressionResolvers>();
        _resolver = new CompositeKeyExpressionResolver(_eventValueProviderResolvers, new KeyResolvers(NullLogger<KeyResolvers>.Instance));
    }
}
