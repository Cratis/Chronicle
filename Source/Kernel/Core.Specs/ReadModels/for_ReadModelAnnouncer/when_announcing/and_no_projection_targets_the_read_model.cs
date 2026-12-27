// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.ReadModels.for_ReadModelAnnouncer.when_announcing;

/// <summary>
/// A reducer may produce the read model: the servers must hear of the change without any projection to register.
/// </summary>
public class and_no_projection_targets_the_read_model : given.a_cluster_with_two_servers
{
    async Task Because() => _unanswered = await _announcer.Announce(_eventStore, ["customers"]);

    [Fact] void should_leave_nobody_unanswered() => _unanswered.ShouldBeEmpty();
    [Fact] void should_tell_the_first_server() => _firstService.Received(1).Register(_eventStore, Arg.Is<IEnumerable<ProjectionDefinition>>(_ => !_.Any()));
    [Fact] void should_tell_the_second_server() => _secondService.Received(1).Register(_eventStore, Arg.Is<IEnumerable<ProjectionDefinition>>(_ => !_.Any()));
}
