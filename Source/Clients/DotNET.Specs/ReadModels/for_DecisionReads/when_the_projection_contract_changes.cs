// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Projections;
using ProtoBuf;

namespace Cratis.Chronicle.ReadModels.for_DecisionReads;

public class when_the_projection_contract_changes
{
    public static TheoryData<Type, string[]> ReviewedMembers => new()
    {
        {
            typeof(ProjectionDefinition),
            [
                "EventSequenceId", "Identifier", "ReadModel", "IsActive", "IsRewindable", "InitialModelState", "From", "Join",
                "Children", "FromEvery", "All", "FromEventProperty", "RemovedWith", "RemovedWithJoin", "LastUpdated", "Tags",
                "AutoMap", "Nested", "SubscribesToAllEvents", "NoAutoMapProperties", "GenerationDelivery", "Graph", "IsVariant"
            ]
        },
        {
            typeof(ChildrenDefinition),
            [
                "IdentifiedBy", "From", "Join", "Children", "All", "FromEventProperty", "RemovedWith", "RemovedWithJoin", "AutoMap",
                "Nested", "NoAutoMapProperties", "Ordering"
            ]
        },
        { typeof(FromDefinition), ["Properties", "Key", "ParentKey", "UpdateOnly"] },
        { typeof(RemovedWithDefinition), ["Key", "ParentKey"] }
    };

    [Theory]
    [MemberData(nameof(ReviewedMembers))]
    public void should_require_new_wire_members_to_be_classified_for_decision_read_admission(Type definition, string[] reviewed)
    {
        var members = definition.GetProperties().Where(property => Attribute.IsDefined(property, typeof(ProtoMemberAttribute)))
            .Select(property => property.Name);

        members.Order(StringComparer.Ordinal).ShouldEqual(reviewed.Order(StringComparer.Ordinal));
    }
}
