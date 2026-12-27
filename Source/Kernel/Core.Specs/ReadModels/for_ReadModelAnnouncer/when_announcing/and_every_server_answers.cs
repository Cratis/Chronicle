// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.ReadModels.for_ReadModelAnnouncer.when_announcing;

public class and_every_server_answers : given.a_cluster_with_two_servers
{
    async Task Because() => _unanswered = await _announcer.Announce(_eventStore, ["orders"]);

    [Fact] void should_leave_nobody_unanswered() => _unanswered.ShouldBeEmpty();
    [Fact] void should_register_only_the_targeting_projection_with_the_first_server() => _firstService.Received(1).Register(_eventStore, Arg.Is<IEnumerable<ProjectionDefinition>>(_ => _.Single().Identifier == "orders-projection"));
    [Fact] void should_register_only_the_targeting_projection_with_the_second_server() => _secondService.Received(1).Register(_eventStore, Arg.Is<IEnumerable<ProjectionDefinition>>(_ => _.Single().Identifier == "orders-projection"));
}
