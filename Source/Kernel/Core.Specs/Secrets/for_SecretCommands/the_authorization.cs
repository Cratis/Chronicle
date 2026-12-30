// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Secrets.for_SecretCommands;

public class the_authorization : Specification
{
    [Fact] void should_require_an_administrator_to_set_a_global_secret() => AdministratorPolicyOf(typeof(SetGlobalSecret)).ShouldEqual(WellKnownAuthorizationPolicies.AdministratorOperations);
    [Fact] void should_require_an_administrator_to_remove_a_global_secret() => AdministratorPolicyOf(typeof(RemoveGlobalSecret)).ShouldEqual(WellKnownAuthorizationPolicies.AdministratorOperations);
    [Fact] void should_not_need_an_administrator_to_set_an_event_store_secret() => AdministratorPolicyOf(typeof(SetSecret)).ShouldBeNull();
    [Fact] void should_need_manage_access_to_set_an_event_store_secret() => StoreAccessMap.ForCommand(typeof(SetSecret)).ShouldEqual(StoreAccess.Manage);
    [Fact] void should_need_manage_access_to_remove_an_event_store_secret() => StoreAccessMap.ForCommand(typeof(RemoveSecret)).ShouldEqual(StoreAccess.Manage);
    [Fact] void should_route_a_store_secret_command_by_event_store_and_namespace() => KernelCommandRouting.For(typeof(SetSecret)).Select(_ => _.Name).ShouldContain("EventStore", "Namespace");

    static string? AdministratorPolicyOf(Type type) => type.GetCustomAttribute<Cratis.Arc.Authorization.AuthorizeAttribute>()?.Policy;
}
