// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Projections.for_Projection.given;

public class a_historical_projection_whose_write_fails_once : a_projection_adding_historical_event_mappings
{
    protected Exception _failure;

    void Establish()
    {
        _options.Value.Returns(new ChronicleOptions { Features = new Features { SkipUnchangedProjectionDefinitionWrites = true } });
        _stateStorage.WriteStateAsync().Returns(Task.FromException(new TimeoutException()), Task.CompletedTask);
    }
}
