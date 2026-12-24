// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.given;

/// <summary>
/// Main has two more orders whose keys are times half a minute apart, both <c language="text">23:59</c> in the default text.
/// </summary>
public class an_overlay_over_close_time_keys : an_overlay_over_an_origin
{
    protected const string DefaultText = "23:59";
    protected static readonly TimeOnly _first = new(23, 59, 0);
    protected static readonly TimeOnly _second = new(23, 59, 30);

    async Task Establish()
    {
        await _origin.ApplyChanges(KeyOf(_first), Changeset(null, Set(null, "status", "first")), SeededAt);
        await _origin.ApplyChanges(KeyOf(_second), Changeset(null, Set(null, "status", "second")), SeededAt);
    }

    protected static Key KeyOf(TimeOnly time) => new(time, ArrayIndexers.NoIndexers);

    protected async Task<IDictionary<TimeOnly, object?>> StatusesInTheOverlay() =>
        (await _overlay.GetInstances(null, 0, 50, ReadModelInstanceVisibility.IncludeUninitialized)).Instances
            .Cast<IDictionary<string, object?>>()
            .Where(row => row["id"] is TimeOnly)
            .ToDictionary(row => (TimeOnly)row["id"]!, row => row["status"]);

    protected async Task Change(TimeOnly time, string status)
    {
        var initial = await _overlay.FindOrDefault(KeyOf(time));
        await _overlay.ApplyChanges(KeyOf(time), Changeset(initial, Set(initial, "status", status)), WrittenAt);
    }

    protected async Task Remove(TimeOnly time)
    {
        var initial = await _overlay.FindOrDefault(KeyOf(time)) ?? new ExpandoObject();
        await _overlay.ApplyChanges(KeyOf(time), Changeset(initial, new Removed(initial)), WrittenAt);
    }
}
