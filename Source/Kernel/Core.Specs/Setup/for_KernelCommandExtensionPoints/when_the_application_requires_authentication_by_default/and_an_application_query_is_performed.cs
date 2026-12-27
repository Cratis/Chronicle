// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries;

namespace Cratis.Chronicle.Setup.for_KernelCommandExtensionPoints.when_the_application_requires_authentication_by_default;

public class and_an_application_query_is_performed : given.a_host_shared_with_an_application_requiring_authentication
{
    QueryResult _withoutCaller;
    QueryResult _signedIn;

    async Task Because()
    {
        _withoutCaller = await Perform<given.ApplicationReadModel>(nameof(given.ApplicationReadModel.GetValue), QueryArguments.Empty);
        using var caller = SignIn();
        _signedIn = await Perform<given.ApplicationReadModel>(nameof(given.ApplicationReadModel.GetValue), QueryArguments.Empty);
    }

    [Fact] void should_refuse_the_query_without_a_caller() => _withoutCaller.IsAuthorized.ShouldBeFalse();
    [Fact] void should_succeed_for_a_signed_in_caller() => _signedIn.IsSuccess.ShouldBeTrue();
    [Fact] void should_return_the_data_to_a_signed_in_caller() => _signedIn.Data.ShouldEqual(new given.ApplicationReadModel("application"));
}
