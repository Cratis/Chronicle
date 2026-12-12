// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceExceptionCodes;

public class when_listing_codes : Specification
{
    static readonly string[] _unavailable = ["NamespaceIncarnationUnavailable", "NamespaceLifecycleNotFound"];
    static readonly string[] _unfenced = ["NamespaceIncarnationUnavailable", "NamespaceIncarnationFencingUnavailable"];

    [Fact] void should_add_the_specific_code_for_an_absent_lifecycle() => NamespaceExceptionCodes.CodesFor(NamespaceIncarnationUnavailable.ForAbsentLifecycle("store", "tenant")).ToArray().ShouldEqual(_unavailable);
    [Fact] void should_add_the_specific_code_for_unavailable_fencing() => NamespaceExceptionCodes.CodesFor(new NamespaceIncarnationUnavailable("store")).ToArray().ShouldEqual(_unfenced);
    [Fact] void should_add_the_specific_code_for_unsupported_commits() => NamespaceExceptionCodes.CodesFor(new NamespaceCommitNotSupported(new InvalidOperationException())).ToArray().ShouldEqual(_unfenced);
    [Fact] void should_keep_the_mismatch_code_alone() => NamespaceExceptionCodes.CodesFor(new NamespaceCommitRejected(NamespaceCommitRejectionReason.IncarnationMismatch)).ToArray().ShouldEqual(["NamespaceIncarnationMismatch"]);
    [Fact] void should_see_through_an_invocation_wrapper() => NamespaceExceptionCodes.CodesFor(new TargetInvocationException(NamespaceIncarnationUnavailable.ForAbsentLifecycle("store", "tenant"))).ToArray().ShouldEqual(_unavailable);
    [Fact] void should_not_classify_an_unrelated_failure() => NamespaceExceptionCodes.CodesFor(new InvalidOperationException("NamespaceIncarnationUnavailable")).ShouldBeEmpty();
    [Fact] void should_throw_the_existing_type_for_an_absent_lifecycle() => NamespaceIncarnationUnavailable.ForAbsentLifecycle("store", "tenant").GetType().ShouldEqual(typeof(NamespaceIncarnationUnavailable));
    [Fact] void should_not_mark_unavailable_fencing_as_an_absent_lifecycle() => new NamespaceIncarnationUnavailable("store").IsLifecycleNotFound.ShouldBeFalse();
}
