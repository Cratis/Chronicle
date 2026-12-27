// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_every_migration_throws : given.a_backfill
{
    int _attempts;

    void Establish()
    {
        _eventNumbers = Enumerable.Range(0, 103).Select(number => (EventSequenceNumber)(ulong)number).ToArray();
        _migrationFailure = () =>
        {
            _attempts++;
            return new InvalidOperationException();
        };
    }

    async Task Because() => await Perform();

    [Fact] void should_attempt_every_event() => _attempts.ShouldEqual(103);
    [Fact] void should_report_the_total() => ErrorMessages.ShouldContain(message => message.Contains("103", StringComparison.Ordinal));
    [Fact] void should_list_the_first_hundred_in_order() =>
        Regex.Matches(string.Join(' ', ErrorMessages), $"{Regex.Escape(EventSequenceId.Log.Value)}#([0-9]+)", RegexOptions.None, TimeSpan.FromSeconds(1))
            .Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))
            .SequenceEqual(Enumerable.Range(0, 100)).ShouldBeTrue();
}
