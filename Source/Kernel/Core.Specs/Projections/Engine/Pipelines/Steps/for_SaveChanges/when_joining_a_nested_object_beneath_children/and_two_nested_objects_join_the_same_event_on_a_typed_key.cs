// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_joining_a_nested_object_beneath_children;

public class and_two_nested_objects_join_the_same_event_on_a_typed_key : given.a_nested_join_beneath_children
{
    static readonly Guid _renamed = Guid.Parse("6f1f6c2e-3c39-4d7a-9a51-0f0e8a3b8f10");
    static readonly Guid _other = Guid.Parse("0b6a2a7e-5e1d-4bb4-8e0a-6f2c0b7e9d21");

    protected override string Schema => """
        {"type":"object","properties":{
          "id":{"type":"string"},
          "employees":{"type":"array","items":{"type":"object","properties":{
            "id":{"type":"string"},
            "billing":{"type":"object","properties":{"companyId":{"type":"string","format":"guid"},"companyName":{"type":"string"}}},
            "shipping":{"type":"object","properties":{"companyId":{"type":"string","format":"guid"},"companyName":{"type":"string"}}}
          }}}
        }}
        """;

    void Establish() => StoreDepartment(
        "dept-a",
        new { id = "e1", billing = new { companyId = _renamed, companyName = "Original" }, shipping = new { companyId = _other, companyName = "Original" } }.AsExpandoObject(),
        new { id = "e2", billing = new { companyId = _other, companyName = "Original" }, shipping = new { companyId = _renamed, companyName = "Original" } }.AsExpandoObject());

    Task Because() => Project(CompanyRenamed(_renamed.ToString(), "Acme", 10));

    [Theory]
    [InlineData("e1", "billing")]
    [InlineData("e2", "shipping")]
    void should_update_the_nested_object_holding_the_key(string employee, string nested) => CompanyName("dept-a", employee, nested).ShouldEqual("Acme");

    [Theory]
    [InlineData("e1", "shipping")]
    [InlineData("e2", "billing")]
    void should_leave_the_nested_object_holding_another_key(string employee, string nested) => CompanyName("dept-a", employee, nested).ShouldEqual("Original");

    [Fact] void should_look_the_children_up_by_the_typed_key() => _result.ChildJoinMappings.Select(_ => _.TargetFor(_result)!.Identifier).ShouldEachConformTo(_ => _.Equals(_renamed));

    protected override ChildrenDefinition Employees() => Children(
        new Dictionary<EventType, FromDefinition>
        {
            [_employeeHired] = new(new Dictionary<PropertyPath, string>(), "employeeId", "departmentId")
        },
        new Dictionary<EventType, JoinDefinition>(),
        new Dictionary<PropertyPath, ChildrenDefinition>
        {
            ["billing"] = Nested("billingCompanyId"),
            ["shipping"] = Nested("shippingCompanyId")
        });

    ChildrenDefinition Nested(string companyIdProperty) => Children(
        new Dictionary<EventType, FromDefinition>
        {
            [_employeeHired] = new(new Dictionary<PropertyPath, string> { ["companyId"] = companyIdProperty }, "employeeId", "departmentId")
        },
        new Dictionary<EventType, JoinDefinition> { [_companyRenamed] = JoinCompanyName() });
}
