// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.ScheduledAppends.for_ScheduledAppends.when_scheduling;

public class an_event_type_with_personal_data : given.a_scheduled_appends_grain
{
    ScheduleAppendResult _result;

    void Establish() =>
        _schema = JsonSchema.FromJson("""{"type":"object","properties":{"endsAt":{"type":"string","compliance":[{"metadataType":"PII","details":""}]}},"required":["endsAt"]}""");

    async Task Because() => _result = await Schedule(_now.AddDays(14));

    [Fact] void should_reject_it() => _result.Status.ShouldEqual(ScheduleAppendStatus.Rejected);
    [Fact] void should_say_it_would_be_held_unprotected() => _result.Errors.Single().ShouldContain("cannot be held unprotected");
    [Fact] async Task should_store_nothing() => (await Pending()).ShouldBeEmpty();
}
