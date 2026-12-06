// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.Observation.for_KernelConnectionErrors.when_classifying_stream_error;

public class with_store_access_refusals : Specification
{
    readonly Status _status = new(StatusCode.PermissionDenied, KernelConnectionErrors.StoreAccessRefusedDetail);
    KernelConnectionErrorKind _marked;
    KernelConnectionErrorKind _unmarked;

    void Because()
    {
        _marked = new RpcException(_status, new Metadata { { KernelConnectionErrors.EntitlementRefusalTrailer, "true" } }).ClassifyStreamError();
        _unmarked = new RpcException(_status).ClassifyStreamError();
    }

    [Fact] void should_recognize_the_marked_entitlement_refusal() => _marked.ShouldEqual(KernelConnectionErrorKind.StoreAccessRefused);
    [Fact] void should_keep_the_legacy_behavior_for_an_unmarked_refusal() => _unmarked.ShouldEqual(KernelConnectionErrorKind.Failure);
}
