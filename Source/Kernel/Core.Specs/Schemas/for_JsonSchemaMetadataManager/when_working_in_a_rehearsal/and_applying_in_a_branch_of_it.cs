// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager.when_working_in_a_rehearsal;

public class and_applying_in_a_branch_of_it : given.a_value_handler_and_a_type_with_one_property
{
    const string Identifier = "9ae5067b-2920-4c97-a263-efe35bec2b43";
    const string Namespace = "tenant-a";
    JsonObject _result;

    void Establish() =>
        _valueHandler.Apply("store", Namespace, Identifier, Arg.Any<JsonNode>()).Returns(Task.FromResult<JsonNode>(JsonValue.Create("protected")));

    async Task Because() => _result = await _manager.Apply("store", BranchScope.ForBranch(Namespace, "Staging", "run-1").ScopedNamespace, _schema, Identifier, _input);

    [Fact] void should_protect_with_the_keys_of_the_namespace() => _result[PropertyName]!.GetValue<string>().ShouldEqual("protected");
}
