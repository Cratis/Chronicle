// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_replaying_in_another_format.given;

/// <summary>
/// A sink that replays into a shadow holding times of day as text, while the read model still holds them as dates.
/// </summary>
public class a_replay_that_holds_times_as_text : for_Sink.given.a_sink_choosing_its_time_mode
{
    protected Key _timeKey;

    async Task Establish()
    {
        var parts = new ExpandoObject();
        ((IDictionary<string, object?>)parts)["opens"] = new TimeOnly(8, 30);
        _timeKey = new FlatCompositeKey(parts, ArrayIndexers.NoIndexers);
        Holds(Primary, TimeOfDayFormat.Date);
        Holds(Shadow, TimeOfDayFormat.Text);
        _collections.ResumeValidatedReplay();
        await _modes.Capture();
    }
}
