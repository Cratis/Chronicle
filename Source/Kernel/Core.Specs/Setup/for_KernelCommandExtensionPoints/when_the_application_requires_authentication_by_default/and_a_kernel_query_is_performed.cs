// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries;
using Cratis.Chronicle.Identities;

namespace Cratis.Chronicle.Setup.for_KernelCommandExtensionPoints.when_the_application_requires_authentication_by_default;

public class and_a_kernel_query_is_performed : given.a_host_shared_with_an_application_requiring_authentication
{
    QueryResult _result;

    async Task Because() => _result = await Perform<IdentityDetails>(
        nameof(IdentityDetails.GetIdentities),
        new() { ["eventStore"] = EventStore, ["namespace"] = Namespace });

    [Fact] void should_authorize_the_query() => _result.IsAuthorized.ShouldBeTrue();
    [Fact] void should_have_no_execution_exceptions() => _result.ExceptionMessages.ShouldBeEmpty();
    [Fact] void should_return_the_identities() => ((IEnumerable<IdentityDetails>)_result.Data).Single().Subject.ShouldEqual(IdentitySubject);
}
