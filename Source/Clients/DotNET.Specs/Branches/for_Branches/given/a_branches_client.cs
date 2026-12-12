// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Branches;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Queries;
using ProtoBuf.Grpc;
using ContractBranches = Cratis.Chronicle.Contracts.Branches.IBranches;

namespace Cratis.Chronicle.Branches.for_Branches.given;

public class a_branches_client : Specification
{
    protected const string EventStore = "some-store";
    protected const string Namespace = "some-namespace";
    protected static readonly DateTimeOffset _started = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    protected Chronicle.Branches.Branches _client;
    internal ContractBranches _branches;
    protected BranchInformationResponse _stored;

    void Establish()
    {
        var connection = Substitute.For<IChronicleConnection, IChronicleServicesAccessor>();
        var services = Substitute.For<IServices>();
        _branches = Substitute.For<ContractBranches>();
        ((IChronicleServicesAccessor)connection).Services.Returns(services);
        services.Branches.Returns(_branches);

        var eventStore = Substitute.For<IEventStore>();
        eventStore.Connection.Returns(connection);
        eventStore.Name.Returns(new EventStoreName(EventStore));
        eventStore.Namespace.Returns(new EventStoreNamespaceName(Namespace));

        _stored = new()
        {
            Name = "Simulation",
            Id = "run-1",
            Kind = BranchKind.Branch,
            Origin = "Main",
            ForkPoint = 41,
            Tags = ["what-if"],
            LeaseDuration = TimeSpan.FromHours(10),
            GracePeriod = TimeSpan.FromHours(5),
            Status = Contracts.Branches.BranchStatus.Active,
            Suffix = "abcdefghij",
            Started = _started,
            LeaseExpires = _started.AddHours(10),
            LastChanged = _started,
            AllowMerge = true,
            Namespace = $"{Namespace}~main~abcdefghij"
        };

        var success = new CommandResult();
        _branches.StartBranch(Arg.Any<StartBranchRequest>(), Arg.Any<CallContext>()).Returns(success);
        _branches.RenewBranch(Arg.Any<RenewBranchRequest>(), Arg.Any<CallContext>()).Returns(success);
        _branches.DiscardBranch(Arg.Any<DiscardBranchRequest>(), Arg.Any<CallContext>()).Returns(success);
        _branches.RegisterRehearsal(Arg.Any<RegisterRehearsalRequest>(), Arg.Any<CallContext>()).Returns(success);
        _branches.MergeBranch(Arg.Any<MergeBranchRequest>(), Arg.Any<CallContext>()).Returns(success);
        _branches.MergeRehearsal(Arg.Any<MergeRehearsalRequest>(), Arg.Any<CallContext>()).Returns(success);
        _branches.GetBranch(Arg.Any<GetBranchRequest>(), Arg.Any<CallContext>()).Returns(_ => new QueryResult<BranchInformationResponse?> { Data = _stored });

        _client = new(eventStore);
    }
}
