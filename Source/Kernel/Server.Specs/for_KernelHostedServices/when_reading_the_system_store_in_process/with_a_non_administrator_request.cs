// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.Server.for_KernelHostedServices.when_reading_the_system_store_in_process;

[Collection("InProcessServices")]
public class with_a_non_administrator_request : given.mapped_grpc_services_with_enforced_entitlements
{
    Exception? _error;

    async Task Because() => _error = await TryReadSystemAs(isAdministrator: false);

    [Fact] void should_refuse_the_read() => (_error is RpcException { StatusCode: StatusCode.PermissionDenied }).ShouldBeTrue();
}
