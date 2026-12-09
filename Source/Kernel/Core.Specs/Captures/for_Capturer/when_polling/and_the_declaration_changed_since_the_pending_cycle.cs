// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.for_Capturer.when_polling;

public class and_the_declaration_changed_since_the_pending_cycle : given.a_capturer
{
    async Task Establish()
    {
        var item = Item("active");
        item["nextStatus"] = "waiting";
        _sourceItems.Add(item);
        _failSavingOnce = _capture.Id;
        await Start();
        await Stop();

        _capture = _capture with { Declaration = _capture.Declaration.Value.Replace("$.status", "$.nextStatus", StringComparison.Ordinal) };
        item["nextStatus"] = "ready";
    }

    async Task Because() => await Start();

    [Fact] void should_read_the_source_again() => _sourceReads.ShouldEqual(2);
    [Fact] void should_append_content_from_the_new_declaration_and_source() => _appends[1].Events.Single().Content["status"]!.GetValue<string>().ShouldEqual("ready");
    [Fact] void should_use_a_new_key_instead_of_reusing_the_pending_cycle_key() => _appends[1].Keys.Single().ShouldNotEqual(_appends[0].Keys.Single());
}
