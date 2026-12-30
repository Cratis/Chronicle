// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.Queries.ModelBound;
using Cratis.Chronicle.Contracts.Secrets;

namespace Cratis.Chronicle.Secrets.for_SecretCommands;

public class the_write_only_guarantee : Specification
{
    string[] _readModelMembers;
    string[] _responseMembers;
    string[] _contractReturns;
    string[] _storeReaders;

    void Because()
    {
        _readModelMembers = [.. typeof(SecretInformation).GetProperties().Select(_ => _.Name).Where(_ => _ != "EqualityContract")];
        _responseMembers = [.. typeof(SecretInformationResponse).GetProperties().Select(_ => _.Name)];
        _contractReturns = [.. typeof(ISecrets).GetMethods().Select(_ => $"{_.Name}:{_.ReturnType.GetGenericArguments().FirstOrDefault()?.ToString()}")];
        _storeReaders = [.. typeof(ISecretStore).GetMethods().Where(_ => _.ReturnType != typeof(Task) && _.ReturnType != typeof(Task<bool>)).Select(_ => _.Name)];
    }

    [Fact] void should_describe_a_secret_without_a_value_in_the_read_model() => _readModelMembers.ShouldContainOnly("Id", "Name", "Scope", "EventStore", "Namespace", "Modified");
    [Fact] void should_describe_a_secret_without_a_value_on_the_wire() => _responseMembers.ShouldContainOnly("Id", "Name", "Scope", "EventStore", "Namespace", "Modified");
    [Fact] void should_have_no_query_that_returns_anything_but_descriptions() => _contractReturns.Single(_ => _.StartsWith("AllSecrets", StringComparison.Ordinal)).ShouldContain("SecretInformationResponse");
    [Fact] void should_only_expose_commands_and_one_query_on_the_wire() => typeof(ISecrets).GetMethods().Select(_ => _.Name).Order().ShouldEqual(["AllSecrets", "RemoveGlobalSecret", "RemoveSecret", "SetGlobalSecret", "SetSecret"]);
    [Fact] void should_have_one_read_model_query() => typeof(SecretInformation).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly).Select(_ => _.Name).Where(_ => !_.StartsWith("op_", StringComparison.Ordinal)).ShouldEqual(["AllSecrets"]);
    [Fact] void should_only_let_the_kernel_read_a_value_through_the_store() => _storeReaders.ShouldEqual(["Get", "List"]);
    [Fact] void should_declare_the_read_model_as_a_read_model() => typeof(SecretInformation).GetCustomAttribute<ReadModelAttribute>().ShouldNotBeNull();
}
