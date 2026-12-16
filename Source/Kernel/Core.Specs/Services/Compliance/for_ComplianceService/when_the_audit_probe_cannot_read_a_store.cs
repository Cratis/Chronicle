// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Services.Compliance.for_ComplianceService;

public class when_the_audit_probe_cannot_read_a_store : given.a_compliance_boundary
{
    string[] _notCovered;

    async Task Because()
    {
        Configure(enforce: true);
        Deny(OtherEventStore);
        FailChecksFor(OtherEventStore);
        _notCovered = await Operate(allowNew: false);
        await Operate(allowNew: false);
    }

    [Fact] void should_report_coverage_unknown_as_a_warning() => string.Join(' ', _audit.Values).ShouldContain("coverage unknown");
    [Fact] void should_warn_once_across_repeated_requests() => _audit.Values.Count(value => value.Contains("coverage unknown")).ShouldEqual(1);
    [Fact] void should_not_attach_the_exception() => _audit.Exceptions.ShouldEachConformTo(exception => exception is null);
    [Fact] void should_not_report_it_as_a_gap() => string.Join(' ', _audit.Values).ShouldNotContain("coverage gap");
    [Fact] void should_name_only_the_failure_type() => string.Join(' ', _audit.Values).ShouldContain(nameof(InvalidOperationException));
    [Fact] void should_not_leak_the_failure_message() => string.Join(' ', _audit.Values).ShouldNotContain("sensitive lookup detail");
    [Fact] void should_still_report_the_denied_store_as_not_covered() => _notCovered.ShouldContain(OtherEventStore.Value);
}
