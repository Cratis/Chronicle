// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Services.Clients.for_ConnectionService.with_real_ownership;

public class identical_keep_alive_refusals_are_repeated : given.a_service_with_real_ownership
{
    readonly Clock _clock = new();
    List<string> _warnings;

    async Task Establish()
    {
        _service.RegistrationTimeProvider = _clock;
        await Open(AuthenticatedCalls.As("alice"));
    }

    async Task Because()
    {
        for (var i = 0; i < 3; i++) await KeepAlive(AuthenticatedCalls.As("bob"));
        _clock.Advance(TimeSpan.FromMinutes(2));
        await KeepAlive(AuthenticatedCalls.As("bob"));
        _warnings = [.. _log.Entries.Where(_ => _.Level == LogLevel.Warning).Select(_ => _.Message)];
    }

    [Fact] void should_log_the_first_refusal_in_each_window() => _warnings.Count.ShouldEqual(2);
    [Fact] void should_report_the_refusals_it_skipped() => _warnings[1].ShouldContain("2 identical refusals suppressed");

    sealed class Clock : TimeProvider
    {
        DateTimeOffset _now = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
