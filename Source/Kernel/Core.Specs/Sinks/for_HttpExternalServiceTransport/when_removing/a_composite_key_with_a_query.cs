// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_removing;

public class a_composite_key_with_a_query : given.a_members_service
{
    async Task Because() => await _transport.Remove("DeleteMember", _key, _call, CancellationToken.None);

    [Fact] void should_delete() => _request.Method.ShouldEqual(HttpMethod.Delete);
    [Fact] void should_take_the_route_and_the_query_from_the_parts_of_the_key() => _request.RequestUri.AbsoluteUri.ShouldEqual("https://members.example/groups/staff/members/ada?force=true&who=ada");
    [Fact] void should_send_no_body() => _body.ShouldBeNull();
}
