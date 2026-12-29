// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager;

public class when_releasing_with_an_unreadable_key_fence : given.a_protected_value
{
    JsonSchemaMetadataManager _manager;
    JsonObject _result;

    void Establish() => _manager = _protection.ManagerWithUnreadableFence(new TimeoutException());

    async Task Because() => _result = await _manager.Release("store", "ns", _schema, Person, _stored);

    [Fact] void should_surface_an_empty_value() => _result["value"]!.GetValue<string>().ShouldEqual(string.Empty);
}
