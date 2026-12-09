// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.Storage.Sinks.for_ReplayContainerNames;

public class when_finding_the_owner_of_a_replay_name : Specification
{
    [Theory]
    [InlineData("other", "replay-x", true)]
    [InlineData("other", "Replay-X", true)]
    [InlineData("x", "replay-x", false)]
    [InlineData("other", "unrelated", false)]
    [InlineData("other", "replay-replay-x", false)]
    public void should_only_find_another_read_model_that_owns_the_replay_name(string identifier, string container, bool isOwner)
    {
        var definition = new ReadModelDefinition(
            identifier,
            container,
            identifier,
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, Schemas.JsonSchema>(),
            []);

        ReplayContainerNames.OwnerOfReplayName("x", "x", [definition]).ShouldEqual(isOwner ? definition : null);
    }
}
