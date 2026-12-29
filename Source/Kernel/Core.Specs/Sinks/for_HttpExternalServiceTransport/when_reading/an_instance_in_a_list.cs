// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_reading;

public class an_instance_in_a_list : given.a_members_service
{
    JsonObject _result;

    void Establish() => _response = "{\"items\":[{\"id\":\"grace\",\"display_name\":\"Grace\"},{\"id\":\"ada\",\"display_name\":\"Ada\"}],\"total\":2}";

    async Task Because() => _result = await _transport.Read("ListMembers", _key, _call, CancellationToken.None);

    [Fact] void should_use_the_parts_of_the_key_in_the_route() => _request.RequestUri.AbsoluteUri.ShouldEqual("https://members.example/groups/staff/members");
    [Fact] void should_return_the_instance_that_matches_the_key() => _result!["display_name"]!.GetValue<string>().ShouldEqual("Ada");
}
