// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;

namespace Cratis.Chronicle.Server;

/// <summary>
/// Prunes old crash dumps at startup after a complete, bounded scan.
/// </summary>
/// <param name="openDirectory">Opens the directory for safe enumeration and deletion.</param>
/// <param name="clock">The clock used to enforce the time budget and report file ages.</param>
internal sealed class CrashDumpRetention(Func<string, ICrashDumpDirectory> openDirectory, TimeProvider clock)
{
    const int EntryLimit = 1000;
    static readonly TimeSpan _timeBudget = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Applies startup retention on the kernel filesystem.
    /// </summary>
    /// <param name="settings">The runtime crash dump settings.</param>
    /// <param name="retain">The number of matching dumps to retain; zero disables pruning.</param>
    /// <param name="logger">The startup logger.</param>
    /// <returns>A task that completes when pruning ends or the time budget expires.</returns>
    internal static Task Apply(CrashDumpSettings settings, int retain, ILogger logger) =>
        new CrashDumpRetention(LinuxCrashDumpDirectory.Open, TimeProvider.System).Prune(settings, retain, logger);

    /// <summary>
    /// Runs a bounded, best-effort prune without blocking startup on filesystem calls.
    /// </summary>
    /// <param name="settings">The runtime crash dump settings.</param>
    /// <param name="retain">The number of matching dumps to retain; zero disables pruning.</param>
    /// <param name="logger">The startup logger.</param>
    /// <returns>A task that completes when pruning ends or the time budget expires.</returns>
    internal async Task Prune(CrashDumpSettings settings, int retain, ILogger logger)
    {
        // Program reads unvalidated options before the host performs options validation.
        if (retain <= 0 || !settings.IsConfigured)
        {
            return;
        }

        var started = clock.GetTimestamp();
        var pruning = Task.Run(() => TryPrune(settings, retain, logger, started));
        try
        {
            var remaining = _timeBudget - clock.GetElapsedTime(started);
            if (remaining > TimeSpan.Zero && await pruning.WaitAsync(remaining, clock).ConfigureAwait(false))
            {
                return;
            }
        }
        catch (TimeoutException)
        {
            // The worker may still be inside a filesystem call. It checks the same deadline before deleting.
        }

        logger.CrashDumpRetentionTimedOut(_timeBudget);
    }

    static string Describe(IEnumerable<CrashDumpFile> files, DateTimeOffset now) =>
        string.Join(", ", files.Select(file => $"{file.Name} ({file.Size} bytes, age {now - file.LastWrite:g})"));

    static bool MatchesFinalName(string name, Regex matcher)
    {
        // Invalid UTF-8 can decode to a replacement character and cannot be safely addressed by name.
        if (name.Contains('\uFFFD') || name.EndsWith(".partial", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return matcher.IsMatch(name);
    }

    bool TryPrune(CrashDumpSettings settings, int retain, ILogger logger, long started)
    {
        try
        {
            if (!settings.TryGetRetentionTarget(out var path, out var matcher))
            {
                logger.CrashDumpPatternNotSupported();
                return true;
            }

            if (Expired(started))
            {
                return false;
            }

            using var directory = openDirectory(path);
            if (Expired(started))
            {
                return false;
            }

            var files = Scan(directory, matcher, started, logger);
            if (Expired(started))
            {
                return false;
            }

            return files is null || PruneScannedFiles(directory, files, retain, logger, started);
        }
        catch (Exception exception)
        {
            // Retention is best-effort and must not fail startup, even if an abandoned operation returns late.
            logger.CrashDumpRetentionFailed(exception);
            return true;
        }
    }

    List<CrashDumpFile>? Scan(ICrashDumpDirectory directory, Regex matcher, long started, ILogger logger)
    {
        var count = 0;
        var names = new HashSet<string>(StringComparer.Ordinal);
        var files = new List<CrashDumpFile>();
        foreach (var name in directory.EnumerateNames())
        {
            if (Expired(started))
            {
                return null;
            }

            if (++count > EntryLimit)
            {
                logger.CrashDumpEntryLimitExceeded(EntryLimit);
                return null;
            }

            if (!MatchesFinalName(name, matcher) || !names.Add(name))
            {
                continue;
            }

            if (directory.ReadRegularFile(name) is { } file)
            {
                files.Add(file);
            }
        }

        return files;
    }

    bool PruneScannedFiles(ICrashDumpDirectory directory, List<CrashDumpFile> files, int retain, ILogger logger, long started)
    {
        var ordered = files.OrderByDescending(file => file.LastWrite).ThenBy(file => file.Name, StringComparer.Ordinal).ToArray();
        var kept = ordered.Take(retain);
        var deleted = new List<CrashDumpFile>();
        try
        {
            foreach (var file in ordered.Skip(retain).Reverse())
            {
                if (Expired(started))
                {
                    return false;
                }

                // Do not remove an entry that changed after the scan, or one that is no longer regular.
                if (directory.ReadRegularFile(file.Name) != file)
                {
                    continue;
                }

                if (Expired(started))
                {
                    return false;
                }

                directory.Delete(file.Name);
                deleted.Add(file);
            }

            return !Expired(started);
        }
        finally
        {
            var now = clock.GetUtcNow();
            logger.CrashDumpRetentionCompleted(Describe(kept, now), Describe(deleted, now));
        }
    }

    bool Expired(long started) => clock.GetElapsedTime(started) >= _timeBudget;
}
