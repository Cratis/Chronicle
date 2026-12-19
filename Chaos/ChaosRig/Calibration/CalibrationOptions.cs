// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Parameters for one calibration run.
/// </summary>
/// <param name="Scenario">The healthy or one-silo scenario.</param>
/// <param name="MemoryLimitBytes">The Docker memory cap per kernel and MongoDB container.</param>
/// <param name="CohortSize">The number of independent reactor applications.</param>
/// <param name="EventsPerSecond">The target append pacing rate.</param>
/// <param name="SampleInterval">The interval between sample ticks.</param>
/// <param name="Duration">The duration of the healthy steady window.</param>
/// <param name="Deadline">The budget for each registration/marker or fault measurement.</param>
/// <param name="Headroom">The factor used to derive proposed criteria.</param>
internal sealed record CalibrationOptions(
    string Scenario,
    long MemoryLimitBytes,
    int CohortSize,
    int EventsPerSecond,
    TimeSpan SampleInterval,
    TimeSpan Duration,
    TimeSpan Deadline,
    double Headroom)
{
    static readonly string[] _flags =
    [
        "--scenario", "--memory-limit-bytes", "--cohort-size", "--events-per-second",
        "--sample-interval", "--duration", "--deadline", "--headroom"
    ];

    /// <summary>
    /// Parses calibration options without starting infrastructure.
    /// </summary>
    /// <param name="args">The options following the calibrate verb.</param>
    /// <returns>The validated options.</returns>
    /// <exception cref="InvalidCalibrationOption">An option or its value is invalid.</exception>
    internal static CalibrationOptions Parse(string[] args)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var index = 0; index < args.Length; index += 2)
        {
            var flag = args[index];
            if (!_flags.Contains(flag) || index + 1 >= args.Length || !values.TryAdd(flag, args[index + 1]))
            {
                throw new InvalidCalibrationOption(flag);
            }
        }

        var scenario = values.GetValueOrDefault("--scenario", "healthy");
        var headroom = values.GetValueOrDefault("--headroom", "1.5");
        if (scenario is not ("healthy" or "one-silo")) throw new InvalidCalibrationOption("--scenario");
        if (!double.TryParse(headroom, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var factor) ||
            !double.IsFinite(factor * ulong.MaxValue) || factor < 1)
        {
            throw new InvalidCalibrationOption("--headroom");
        }

        return new(
            scenario,
            PositiveInteger(values, "--memory-limit-bytes", 1610612736, long.MaxValue),
            (int)PositiveInteger(values, "--cohort-size", 27, int.MaxValue),
            (int)PositiveInteger(values, "--events-per-second", 10, 1000),
            DurationOption(values, "--sample-interval", "1s"),
            DurationOption(values, "--duration", "60s"),
            DurationOption(values, "--deadline", "120s"),
            factor);
    }

    static long PositiveInteger(Dictionary<string, string> values, string flag, long fallback, long max)
    {
        if (!values.TryGetValue(flag, out var text)) return fallback;
        return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > 0 && value <= max
            ? value
            : throw new InvalidCalibrationOption(flag);
    }

    static TimeSpan DurationOption(Dictionary<string, string> values, string flag, string fallback)
    {
        var text = values.GetValueOrDefault(flag, fallback);
        if (text.Length < 2 || !double.TryParse(text[..^1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount))
        {
            throw new InvalidCalibrationOption(flag);
        }

        var milliseconds = text[^1] switch
        {
            's' => amount * 1000,
            'm' => amount * 60000,
            'h' => amount * 3600000,
            _ => 0
        };
        return double.IsFinite(milliseconds) && milliseconds is >= 1 and <= uint.MaxValue - 1
            ? TimeSpan.FromMilliseconds(milliseconds)
            : throw new InvalidCalibrationOption(flag);
    }
}
