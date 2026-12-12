// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using ProtoBuf;

namespace Cratis.Chronicle.Events.for_EventContextConverters;

public class when_round_tripping_the_rehearsal_and_branch : Specification
{
    EventContext _result;
    EventContext _production;

    void Because()
    {
        _result = RoundTrip(EventContext.EmptyWithEventSourceId("source") with
        {
            Rehearsal = "Staging",
            Branch = new BranchReference("Simulation", "run-1")
        });
        _production = RoundTrip(EventContext.EmptyWithEventSourceId("source"));
    }

    [Fact] void should_carry_the_rehearsal() => _result.Rehearsal.ShouldEqual(new RehearsalName("Staging"));
    [Fact] void should_carry_the_branch() => _result.Branch.ShouldEqual(new BranchReference("Simulation", "run-1"));
    [Fact] void should_have_no_rehearsal_for_production() => _production.Rehearsal.ShouldBeNull();
    [Fact] void should_have_no_branch_for_production() => _production.Branch.ShouldBeNull();

    static EventContext RoundTrip(EventContext context)
    {
        using var stream = new MemoryStream();
        Serializer.Serialize(stream, context.ToContract());
        stream.Position = 0;
        return Serializer.Deserialize<Contracts.Events.EventContext>(stream).ToClient();
    }
}
