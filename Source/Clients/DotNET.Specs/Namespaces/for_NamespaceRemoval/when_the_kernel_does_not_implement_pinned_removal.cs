// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemoval;

public class when_the_kernel_does_not_implement_pinned_removal : given.a_namespace_removal
{
    void Establish() => _namespaces.RemoveNamespaceIncarnation(default!, default).ReturnsForAnyArgs<Task<Contracts.Commands.CommandResult>>(_ => throw new RpcException(new Status(StatusCode.Unimplemented, "unknown method")));

    async Task Because() => _error = await Catch.Exception(() => Remove(new NamespaceIncarnationId(Guid.NewGuid())));

    [Fact] void should_report_that_it_is_not_supported() => _error.ShouldBeOfExactType<NamespaceBindingsNotSupported>();
}
