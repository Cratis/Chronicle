// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Monads;

namespace Cratis.Chronicle.ReadModels.for_ReadModelAnnouncer.when_announcing;

public class and_a_projection_does_not_fit_the_read_model : given.a_cluster_with_two_servers
{
    void Establish()
    {
        var error = new ProjectionRegistrationError(new Dictionary<ProjectionId, Exception> { ["orders-projection"] = new InvalidOperationException("Unknown property") });
        _firstService.Register(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<ProjectionDefinition>>()).Returns(Result<ProjectionRegistrationError>.Failed(error));
    }

    async Task Because() => _unanswered = await _announcer.Announce(_eventStore, ["orders"]);

    [Fact] void should_count_the_server_as_having_answered() => _unanswered.ShouldBeEmpty();
}
