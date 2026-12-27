// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Monads;

namespace Cratis.Chronicle.ReadModels.for_ReadModelAnnouncer.when_announcing;

public class and_a_server_does_not_answer : given.a_cluster_with_two_servers
{
    static readonly TimeoutException _reason = new("No answer");

    void Establish() => _firstService
        .Register(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<ProjectionDefinition>>())
        .Returns(Task.FromException<Result<ProjectionRegistrationError>>(_reason));

    async Task Because() => _unanswered = await _announcer.Announce(_eventStore, ["orders"]);

    [Fact] void should_name_only_that_server() => _unanswered.Single().Server.ShouldEqual(_firstServer.ToString());
    [Fact] void should_give_the_reason() => _unanswered.Single().Reason.ShouldEqual(_reason);
    [Fact] void should_still_tell_the_other_server() => _secondService.Received(1).Register(_eventStore, Arg.Any<IEnumerable<ProjectionDefinition>>());
}
