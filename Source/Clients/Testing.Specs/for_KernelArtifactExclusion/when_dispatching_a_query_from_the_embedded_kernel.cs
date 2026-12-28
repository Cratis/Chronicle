// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelCore;

using Cratis.Arc.Queries;
using Cratis.Chronicle.Testing.for_KernelArtifactExclusion.given;
using AdminPasswordStatus = KernelCore::Cratis.Chronicle.Security.AdminPasswordStatus;

namespace Cratis.Chronicle.Testing.for_KernelArtifactExclusion;

public class when_dispatching_a_query_from_the_embedded_kernel : an_application_host_with_the_kernel
{
    QueryResult _result;

    protected override bool KernelBeforeClient => false;

    async Task Because() => _result = await DispatchAKernelQuery();

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_return_the_admin_setup_status() => _result.Data.ShouldEqual(new AdminPasswordStatus(false, null, string.Empty));
}
