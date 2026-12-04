// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Grpc.Core;

namespace Cratis.Chronicle.ReadModels.for_ReadModelProducerWriteGuard;

public class when_refusing_a_restricted_producer : Specification
{
    Exception _exception;
    IReadModelSinkProvenance _provenance;

    void Establish() => _provenance = Substitute.For<IReadModelSinkProvenance>();

    async Task Because() => _exception = await Catch.Exception(() => ReadModelProducerWriteGuard.Ensure(_provenance, "store", true));

    [Fact] void should_throw_permission_denied() => ((RpcException)_exception).StatusCode.ShouldEqual(StatusCode.PermissionDenied);
    [Fact] void should_preserve_provenance_before_refusing() => _provenance.Received(1).Preserve(Arg.Any<EventStoreName>());
    [Fact] void should_refuse_without_provenance() => Catch.Exception(() => ReadModelProducerWriteGuard.Refuse(true)).ShouldBeOfExactType<RpcException>();
}
