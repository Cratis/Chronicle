// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable CA1848 // The specs log through the same extension methods callers use.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics.for_RepeatedFailureLoggerProvider.given;
using Cratis.Chronicle.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Diagnostics.for_RepeatedFailureLoggerProvider;

public class when_counting_identical_lines : Specification
{
    [Fact]
    void should_report_the_exact_number_suppressed_during_a_concurrent_burst()
    {
        using var logging = new LineLoggingSession();
        var formatted = 0;

        Parallel.For(0, 100, _ =>
            logging.Logger.Log(LogLevel.Error, 42, State("Observed {Value}", 7), null, (_, _) =>
            {
                Interlocked.Increment(ref formatted);
                return "Observed 7";
            }));
        var writtenBeforeFlush = logging.WrittenLines;
        logging.Dispose();

        formatted.ShouldEqual(100);
        writtenBeforeFlush.Single().ShouldEqual("Observed 7");
        logging.Summaries.Single().ShouldEqual((LogLevel.Error, 99L, LineLoggingSession.Category, "Observed 7", 3d));
    }

    [Fact]
    void should_count_equal_watchdog_concepts_but_write_the_warning_for_another_observer()
    {
        using var logging = new LineLoggingSession();
        var factory = Substitute.For<ILoggerFactory>();
        factory.CreateLogger(Arg.Any<string>()).Returns(logging.Logger);
        var logger = new Logger<Observer>(factory);

        logger.WatchdogReplayJobMissing("first", "orders", "production");
        logger.WatchdogReplayJobMissing("first", "orders", "production");
        logger.WatchdogReplayJobMissing("second", "orders", "production");
        logging.Dispose();

        logging.WrittenLines.Length.ShouldEqual(2);
        logging.WrittenLines[1].ShouldContain("second");
        logging.Summaries.Single().ShouldEqual((LogLevel.Warning, 1L, LineLoggingSession.Category, logging.WrittenLines[0], 3d));
    }

    [Theory]
    [InlineData("category")]
    [InlineData("event number")]
    [InlineData("event name")]
    [InlineData("level")]
    [InlineData("template")]
    [InlineData("argument name")]
    [InlineData("argument value")]
    [InlineData("argument type")]
    [InlineData("concept type")]
    void should_write_entries_with_distinct_structured_identity_even_with_identical_rendered_text(string difference)
    {
        using var logging = new LineLoggingSession();
        var logger = difference == "category" ? logging.ForCategory("other") : logging.Logger;
        var originalValue = difference == "concept type" ? (object)new ObserverId("shared") : 7;
        var changedValue = difference switch
        {
            "argument value" => 8,
            "argument type" => "7",
            "concept type" => new EventStoreName("shared"),
            _ => originalValue
        };
        var eventId = new EventId(difference == "event number" ? 2 : 1, difference == "event name" ? "Other" : "Observed");
        var level = difference == "level" ? LogLevel.Error : LogLevel.Warning;
        var template = difference == "template" ? "Other {Value}" : "Observed {Value}";
        var name = difference == "argument name" ? "Other" : "Value";

        logging.Logger.Log(LogLevel.Warning, new EventId(1, "Observed"), State("Observed {Value}", originalValue), null, (_, _) => "same text");
        logger.Log(level, eventId, State(template, changedValue, name), null, (_, _) => "same text");

        logging.WrittenLines.Length.ShouldEqual(2);
    }

    [Theory]
    [InlineData(LogLevel.Debug, true)]
    [InlineData(LogLevel.Information, true)]
    [InlineData(LogLevel.Critical, true)]
    [InlineData(LogLevel.Warning, false)]
    void should_write_every_occurrence_when_the_level_or_configuration_does_not_enable_counting(LogLevel level, bool enabled)
    {
        using var logging = new LineLoggingSession(seconds: enabled ? 60 : 0);

        logging.Logger.Log(level, "Observed {Value}", 7);
        logging.Logger.Log(level, "Observed {Value}", 7);
        logging.Dispose();

        logging.PollInterval.ShouldEqual(RepeatedFailureLog.DefaultWindow);
        logging.WrittenLines.Length.ShouldEqual(2);
        logging.Summaries.ShouldBeEmpty();
    }

    static KeyValuePair<string, object?>[] State(string template, object value, string name = "Value") =>
        [new(name, value), new("{OriginalFormat}", template)];
}
