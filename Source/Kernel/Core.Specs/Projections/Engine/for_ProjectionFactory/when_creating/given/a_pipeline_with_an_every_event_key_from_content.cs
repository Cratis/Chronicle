// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating.given;

public class a_pipeline_with_an_every_event_key_from_content : a_keyed_projection_pipeline
{
    protected virtual string? KeyFormat => null;

    async Task Establish()
    {
        _definition = _definition.WithoutFrom().WithoutChildren().WithEveryProperty("total", "$add(amount)");
        _definition = _definition with
        {
            SubscribesToAllEvents = true,
            FromEvery = _definition.FromEvery with { Key = "account" }
        };
        if (KeyFormat is { } format)
        {
            _readModel.Schemas[ReadModelGeneration.First].Properties["id"].Format = format;
        }

        await Start();
    }
}
