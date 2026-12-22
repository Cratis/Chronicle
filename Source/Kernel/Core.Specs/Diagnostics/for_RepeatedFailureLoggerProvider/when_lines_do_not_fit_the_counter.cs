// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable CA1848 // The specs log through the same extension methods callers use.

using Cratis.Chronicle.Diagnostics.for_RepeatedFailureLoggerProvider.given;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Diagnostics.for_RepeatedFailureLoggerProvider;

public class when_lines_do_not_fit_the_counter : Specification
{
    [Theory]
    [InlineData("key")]
    [InlineData("rendered text")]
    [InlineData("combined length")]
    [InlineData("unsupported value")]
    [InlineData("unstructured state")]
    void should_write_every_occurrence_without_retaining_an_unsafe_line(string reason)
    {
        using var logging = new LineLoggingSession();
        var value = reason switch
        {
            "key" => new string('v', 4096),
            "combined length" => new string('v', 2200),
            "unsupported value" => (object)new Version(1, 0),
            _ => 7
        };
        var message = reason switch
        {
            "rendered text" => new string('m', 4096),
            "combined length" => new string('m', 2200),
            _ => "Observed something"
        };
        KeyValuePair<string, object?>[] structured = [new("Value", value), new("{OriginalFormat}", "Observed {Value}")];
        var state = reason == "unstructured state" ? (object)"not structured" : structured;

        logging.Logger.Log(LogLevel.Warning, 0, state, null, (_, _) => message);
        logging.Logger.Log(LogLevel.Warning, 0, state, null, (_, _) => message);
        logging.Dispose();

        logging.WrittenLines.Length.ShouldEqual(2);
        logging.Summaries.ShouldBeEmpty();
    }

    [Fact]
    void should_still_count_failures_by_kind_when_the_line_budget_is_full()
    {
        using var logging = new LineLoggingSession(maxLines: 1);
        logging.Logger.LogWarning("Observed {Value}", 1);
        logging.Logger.LogWarning("Observed {Value}", 2);
        logging.Logger.LogWarning("Observed {Value}", 2);

        logging.Logger.ReadingFailed(new TimeoutException(), 1);
        logging.Logger.ReadingFailed(new TimeoutException(), 2);

        logging.WrittenLines.Count(line => line.StartsWith("Reading", StringComparison.Ordinal)).ShouldEqual(1);
    }

    [Theory]
    [InlineData(1, 1024 * 1024)]
    [InlineData(1024, 2000)]
    void should_write_new_lines_at_capacity_but_keep_counting_tracked_lines(int lines, int bytes)
    {
        using var logging = new LineLoggingSession(maxLines: lines, maxBytes: bytes);
        var tracked = new string('a', 200);
        var overflow = new string('b', 200);
        var logger = logging.Logger;
        logger.LogWarning("Observed {Value}", tracked);

        logger.LogWarning("Observed {Value}", overflow);
        logger.LogWarning("Observed {Value}", overflow);
        logger.LogWarning("Observed {Value}", tracked);
        logging.Clock.Advance(TimeSpan.FromSeconds(3));
        logging.Poll();
        logger.LogWarning("Observed {Value}", overflow);
        logger.LogWarning("Observed {Value}", overflow);
        logging.Dispose();

        logging.WrittenLines.ShouldContainOnly($"Observed {tracked}", $"Observed {overflow}", $"Observed {overflow}", $"Observed {overflow}");
        logging.Summaries.Select(report => report.Message).ShouldContainOnly($"Observed {tracked}", $"Observed {overflow}");
    }
}
