// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;

namespace Cratis.Chronicle.Specs.ExternalServices.for_ExternalServiceBuilder;

public class when_building_an_http_service_with_shaped_operations : Specification
{
    ExternalServiceDefinition _result;

    void Because()
    {
        var builder = new Chronicle.ExternalServices.ExternalServiceBuilder();
        builder.Http("https://groups.example.com")
            .AllowWrites()
            .HttpUpsert("PatchMember", HttpMethod.Patch, "/groups/{group}/members/{member}", _ => _
                .WithPatchBody()
                .RenameProperty("display_name", "DisplayName")
                .OmitProperty("Id")
                .WithValue("source", "chronicle")
                .WithEnvironmentValue("password", "MEMBER_PASSWORD"))
            .HttpRead("ListMembers", HttpMethod.Get, "/groups/{group}/members", _ => _
                .SelectFromResponse("items")
                .MatchResponse("id", "{member}"));
        _result = builder.Build("GroupsApi", "GroupsApi");
    }

    ExternalServiceOperation Patch => _result.Endpoint.Writes!.Operations["PatchMember"];
    ExternalServiceOperation List => _result.Endpoint.Writes!.Operations["ListMembers"];

    [Fact] void should_send_a_patch() => Patch.Body.ShouldEqual(ExternalServiceOperationBody.Patch);
    [Fact] void should_rename_the_property() => Patch.BodyMap["display_name"].ShouldEqual("DisplayName");
    [Fact] void should_omit_the_property() => Patch.BodyOmit.ShouldContainOnly("Id");
    [Fact] void should_add_the_value() => Patch.BodyValues["source"].ShouldEqual("chronicle");
    [Fact] void should_refer_to_the_environment_variable_and_not_hold_the_secret() => Patch.BodyValues["password"].ShouldEqual("{env:MEMBER_PASSWORD}");
    [Fact] void should_select_from_the_response() => List.ResponsePath.ShouldEqual("items");
    [Fact] void should_match_the_response_with_a_part_of_the_key() => List.ResponseMatch["id"].ShouldEqual("{member}");
}
