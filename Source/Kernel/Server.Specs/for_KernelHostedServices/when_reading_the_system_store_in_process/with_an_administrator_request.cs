// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.for_KernelHostedServices.when_reading_the_system_store_in_process;

[Collection("InProcessServices")]
public class with_an_administrator_request : given.mapped_grpc_services_with_enforced_entitlements
{
    Exception? _error;

    async Task Because() => _error = await TryReadSystemAs(isAdministrator: true);

    [Fact] void should_allow_the_read() => _error.ShouldBeNull();
}
