// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.Storage.Sinks.for_Sinks.when_getting_for_known_type;

public class and_the_time_of_day_format_changes : given.named_sinks
{
    ISink _textSink;
    ISink _result;

    async Task Because()
    {
        var date = ReadModel(SinkName.Default);
        var text = date with { TimesOfDay = TimeOfDayFormat.Text };
        _textSink = Substitute.For<ISink>();
        _defaultFactory.CreateFor(string.Empty, string.Empty, text).Returns(_textSink);
        (await _sinks.GetFor(date)).ShouldEqual(_defaultSink);

        _result = await _sinks.GetFor(text);
    }

    [Fact] void should_replace_the_cached_sink() => _result.ShouldEqual(_textSink);
}
