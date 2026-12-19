// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Selects recovery cases and their resource bounds without starting infrastructure.
/// </summary>
/// <param name="Cases">The cases to run, in order.</param>
/// <param name="Output">The verdict directory.</param>
/// <param name="CaseDeadline">The budget for setup and execution of each case.</param>
/// <param name="MemoryLimitBytes">The cap applied to each kernel.</param>
internal sealed record RecoveryOptions(IReadOnlyList<string> Cases, string Output, TimeSpan CaseDeadline, long MemoryLimitBytes)
{
    const int DefaultDeadlineMinutes = 15;
    const int DefaultMemoryLimitMegabytes = 1536;
    const long BytesPerMegabyte = 1024L * 1024;
    static readonly string[] _cases = ["reconnect", "memory", "rolling"];

    /// <summary>
    /// Parses the options of the recover verb.
    /// </summary>
    /// <param name="args">The arguments following recover.</param>
    /// <returns>The validated selection and resource bounds.</returns>
    /// <exception cref="InvalidRecoveryInvocation">The supplied options are invalid.</exception>
    internal static RecoveryOptions Parse(string[] args)
    {
        var values = ReadOptions(args);
        var selection = values.GetValueOrDefault("--case");
        IReadOnlyList<string> cases = selection switch
        {
            "all" => _cases,
            not null when _cases.Contains(selection) => [selection],
            _ => throw new InvalidRecoveryInvocation("Use recover --case reconnect|memory|rolling|all.")
        };
        var output = values.GetValueOrDefault("--output", Path.Combine("Chaos", "runs", $"recovery-{Guid.NewGuid():N}"));
        var minutes = PositiveInteger(values, "--case-deadline", DefaultDeadlineMinutes);
        if (minutes > DefaultDeadlineMinutes) throw new InvalidRecoveryInvocation("--case-deadline cannot exceed 15 minutes.");
        var megabytes = PositiveInteger(values, "--memory-limit-mb", DefaultMemoryLimitMegabytes);
        return new(cases, output, TimeSpan.FromMinutes(minutes), megabytes * BytesPerMegabyte);
    }

    static Dictionary<string, string> ReadOptions(string[] args)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var index = 0; index < args.Length; index++)
        {
            var flag = args[index];
            if (flag is not ("--case" or "--output" or "--case-deadline" or "--memory-limit-mb"))
            {
                throw new InvalidRecoveryInvocation($"Unknown recover option: {flag}");
            }
            if (++index == args.Length) throw new InvalidRecoveryInvocation($"Missing value for {flag}.");
            var value = args[index];
            if (string.IsNullOrWhiteSpace(value) || value.StartsWith("--", StringComparison.Ordinal))
            {
                throw new InvalidRecoveryInvocation($"Missing value for {flag}.");
            }
            if (!values.TryAdd(flag, value)) throw new InvalidRecoveryInvocation($"Duplicate recover option: {flag}.");
        }
        return values;
    }

    static int PositiveInteger(Dictionary<string, string> values, string flag, int fallback)
    {
        if (!values.TryGetValue(flag, out var value)) return fallback;
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number <= 0)
        {
            throw new InvalidRecoveryInvocation($"{flag} requires a positive whole number.");
        }
        return number;
    }
}
