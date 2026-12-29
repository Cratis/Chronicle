// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_reading;

public class a_list_without_the_instance : given.a_members_service
{
    JsonObject _result;

    void Establish() => _response = "{\"items\":[{\"id\":\"grace\"}]}";

    async Task Because() => _result = await _transport.Read("ListMembers", _key, _call, CancellationToken.None);

    [Fact] void should_find_nothing() => _result.ShouldBeNull();
}
