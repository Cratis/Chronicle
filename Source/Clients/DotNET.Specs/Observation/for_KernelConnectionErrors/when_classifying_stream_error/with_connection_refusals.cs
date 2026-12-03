// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.Observation.for_KernelConnectionErrors.when_classifying_stream_error;

public class with_connection_refusals : Specification
{
    readonly RpcException _refusal = new(new Status(StatusCode.PermissionDenied, "The connection is not available to the caller."));
    KernelConnectionErrorKind _direct;
    KernelConnectionErrorKind _onlyRefusals;
    KernelConnectionErrorKind[] _mixed;
    KernelConnectionErrorKind[] _otherDenials;

    void Because()
    {
        _direct = _refusal.ClassifyStreamError();
        _onlyRefusals = new AggregateException(_refusal, _refusal).ClassifyStreamError();
        _mixed = new Exception[]
        {
            new InvalidOperationException(),
            new RpcException(new Status(StatusCode.FailedPrecondition, "ClientIsNotConnected"))
        }.Select(other => new AggregateException(_refusal, other).ClassifyStreamError()).ToArray();
        _otherDenials = new[]
        {
            new RpcException(new Status(StatusCode.PermissionDenied, "Permission denied."), "The connection is not available to the caller."),
            new RpcException(new Status(StatusCode.PermissionDenied, "the connection is not available to the caller."))
        }.Select(exception => exception.ClassifyStreamError()).ToArray();
    }

    [Fact] void should_recognize_the_exact_status_and_detail() => _direct.ShouldEqual(KernelConnectionErrorKind.ConnectionRefused);
    [Fact] void should_recognize_an_aggregate_of_only_refusals() => _onlyRefusals.ShouldEqual(KernelConnectionErrorKind.ConnectionRefused);
    [Fact] void should_treat_refusals_as_failures_in_mixed_aggregates() => _mixed.ShouldEqual([KernelConnectionErrorKind.Failure, KernelConnectionErrorKind.Failure]);
    [Fact] void should_treat_other_denial_details_as_failures() => _otherDenials.ShouldEqual([KernelConnectionErrorKind.Failure, KernelConnectionErrorKind.Failure]);
}
