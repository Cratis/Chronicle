// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Contracts.Branches;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.Identities;
using Cratis.Chronicle.Transactions;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Branches.for_Branches.when_starting;

public class a_branch_from_the_event_log : given.a_branches_client
{
    IBranch _branch;
    StartBranchRequest _request;
    EventLog _eventLog;

    void Establish()
    {
        _branches.StartBranch(Arg.Do<StartBranchRequest>(request => _request = request), Arg.Any<CallContext>());
        _eventLog = new EventLog(
            EventStore,
            Namespace,
            Substitute.For<Connections.IChronicleConnection>(),
            Substitute.For<IEventTypes>(),
            Substitute.For<IConstraints>(),
            Substitute.For<IEventSerializer>(),
            Substitute.For<ICorrelationIdAccessor>(),
            Substitute.For<IConcurrencyScopeStrategies>(),
            Substitute.For<ICausationManager>(),
            Substitute.For<IUnitOfWorkManager>(),
            Substitute.For<IIdentityProvider>(),
            new JsonSerializerOptions())
        {
            Branches = _client
        };
    }

    async Task Because() => _branch = await _eventLog.Branch("Simulation", "run-1", new BranchLease(TimeSpan.FromHours(10), TimeSpan.FromHours(5)), ["what-if"]);

    [Fact] void should_start_it_from_main() => _request.Origin.ShouldEqual("Main");
    [Fact] void should_start_it_in_the_namespace_of_the_event_log() => (_request.EventStore, _request.Namespace).ShouldEqual((EventStore, Namespace));
    [Fact] void should_carry_the_tags() => _request.Tags.ShouldContainOnly("what-if");
    [Fact] void should_tell_the_namespace_the_branch_is_addressed_as() => _branch.Namespace.Value.ShouldEqual($"{Namespace}~main~abcdefghij");
}
