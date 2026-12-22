// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable CA1848 // The specs log through the same extension methods callers use.

using Cratis.Chronicle.Diagnostics.for_RepeatedFailureLoggerProvider.given;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Diagnostics.for_RepeatedFailureLoggerProvider;

public class when_a_line_window_ends : Specification
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_report_the_ended_window_and_write_the_first_line_again(bool pollFirst)
    {
        using var logging = new LineLoggingSession();
        var logger = logging.Logger;
        logger.LogWarning("Observed {Value}", 7);
        logger.LogWarning("Observed {Value}", 7);
        logger.LogWarning("Observed {Value}", 7);
        logging.Clock.Advance(TimeSpan.FromSeconds(2));
        logging.Poll();
        var earlyReports = logging.Summaries;
        logging.Clock.Advance(TimeSpan.FromSeconds(1));

        if (pollFirst)
        {
            logging.Poll();
        }

        logger.LogWarning("Observed {Value}", 7);
        logging.Poll();
        logging.Dispose();

        logging.PollInterval.ShouldEqual(TimeSpan.FromSeconds(3));
        earlyReports.ShouldBeEmpty();
        logging.WrittenLines.ShouldContainOnly("Observed 7", "Observed 7");
        logging.Summaries.Single().ShouldEqual((LogLevel.Warning, 2L, LineLoggingSession.Category, "Observed 7", 3d));
    }
}
