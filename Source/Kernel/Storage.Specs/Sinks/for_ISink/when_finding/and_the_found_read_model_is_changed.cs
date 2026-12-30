// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_finding;

/// <summary>
/// A projection changes the state it reads before it writes. The read must hand out a copy, or the stored
/// read model changes without a write, and the next write is applied twice.
/// </summary>
/// <typeparam name="THarness">The <see cref="ISinkHarness"/> supplying the implementation under specification.</typeparam>
public abstract class and_the_found_read_model_is_changed<THarness> : given.an_accumulating_read_model<THarness>
    where THarness : ISinkHarness, new()
{
    int _stored;
    int _storedInPrimary;

    async Task Establish() => await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 42UL);

    async Task Because()
    {
        ((IDictionary<string, object?>)(await _sink.FindOrDefault(_key))!)["count"] = 99;
        ((IDictionary<string, object?>)(await _sink.FindInPrimaryOrDefault(_key))!)["count"] = 98;
        _stored = await CurrentCount();
        _storedInPrimary = Convert.ToInt32(((IDictionary<string, object?>)(await _sink.FindInPrimaryOrDefault(_key))!)["count"], CultureInfo.InvariantCulture);
    }

    [Fact] public void should_keep_the_stored_read_model() => _stored.ShouldEqual(1);
    [Fact] public void should_keep_the_stored_read_model_in_the_primary() => _storedInPrimary.ShouldEqual(1);
}
