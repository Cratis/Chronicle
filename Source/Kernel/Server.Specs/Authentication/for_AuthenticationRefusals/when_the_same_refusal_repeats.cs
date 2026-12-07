// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Server.Authentication.for_AuthenticationRefusals;

public class when_the_same_refusal_repeats : given.an_external_authority
{
    void Establish() => _authentication.ServiceProvider.GetRequiredService<AuthenticationRefusals>().Clock = new FixedClock();

    async Task Because()
    {
        await Refuse();
        await Refuse();
    }

    [Fact] void should_log_a_single_warning() => Warnings.Count().ShouldEqual(1);

    sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2040, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }
}
