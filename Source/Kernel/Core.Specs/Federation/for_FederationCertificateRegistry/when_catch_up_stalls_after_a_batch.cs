// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationCertificateRegistry;

public class when_catch_up_stalls_after_a_batch : given.a_federation_registry
{
    Exception? _exception;
    IReadOnlyList<FederationEnrollmentState> _enrollments;

    void Establish()
    {
        var now = DateTimeOffset.UnixEpoch;
        Seed("first", new FederationEnrollmentCreated("first-subject", "first-instance", "hash", now, now.AddDays(1), "system"));
        Seed("second", new FederationEnrollmentCreated("second-subject", "second-instance", "hash", now.AddSeconds(1), now.AddDays(1), "system"));
    }

    async Task Because()
    {
        var clock = new given.TimerClock();
        using var registry = CreateCertificateRegistry(timeProvider: clock);
        _exception = await TimeOutAfterFirstBatch(() => registry.GetEnrollments(), clock);
        _enrollments = await registry.GetEnrollments().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    [Fact] void should_report_a_timeout() => _exception.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_return_both_enrollments_on_retry() => _enrollments.Select(_ => _.Id).ToArray().ShouldEqual(["first", "second"]);
}
