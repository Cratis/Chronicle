// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPortPolicy;

public class when_asking_whether_a_path_is_the_peer_service : Specification
{
    [Fact] void should_say_so_for_a_pull() => FederationPortPolicy.IsPeerService(FederationPortPolicy.ServicePathPrefix + "Pull").ShouldBeTrue();
    [Fact] void should_say_so_for_a_serve() => FederationPortPolicy.IsPeerService(FederationPortPolicy.ServeServicePathPrefix + "Serve").ShouldBeTrue();
    [Fact] void should_say_so_whatever_the_casing() => FederationPortPolicy.IsPeerService(FederationPortPolicy.ServicePathPrefix.ToUpperInvariant() + "PULL").ShouldBeTrue();
    [Fact] void should_not_say_so_for_redeeming_a_code() => FederationPortPolicy.IsPeerService(FederationEnrollmentRoutes.Redeem).ShouldBeFalse();
    [Fact] void should_not_say_so_for_fetching_the_authority() => FederationPortPolicy.IsPeerService(FederationEnrollmentRoutes.Authority).ShouldBeFalse();
}
