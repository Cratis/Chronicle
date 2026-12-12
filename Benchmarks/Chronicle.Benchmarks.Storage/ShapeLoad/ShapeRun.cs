// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Benchmarks.Shape;
using Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad;

/// <summary>Runs the storage-only shape mode without starting BenchmarkDotNet.</summary>
internal static class ShapeRun
{
    /// <summary>Loads and reports each requested provider, disposing the test hosts at the end.</summary>
    /// <param name="options">Validated shape load options.</param>
    /// <param name="loadAtStart">The advisory machine-load reading.</param>
    /// <returns>Zero on success, one on provider failure, or four when the budget expires.</returns>
    /// <exception cref="InvalidOperationException">No shape plan was selected.</exception>
    public static async Task<int> Execute(StorageRunOptions options, LoadReading loadAtStart)
    {
        var plan = options.ShapePlan ?? throw new InvalidOperationException("A shape load plan is required.");
        var timeout = TimeSpan.FromMinutes(options.Confirmed ? 240 : 60);
        using var budget = new RunBudget(timeout);
        RunBudget.Current = budget;
        var catalog = ShapeCatalog.Generate(plan.Profile);
        var stamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        var directory = Path.Combine(options.OutputDirectory, stamp);
        Directory.CreateDirectory(directory);
        await Console.Out.WriteLineAsync($"Results: {directory}");
        var summary = new List<string> { $"# {plan.Profile.Name} shape load summary", string.Empty };
        var explained = new Dictionary<StorageProvider, ExplainResult>();
        var exitCode = 0;
        try
        {
            foreach (var provider in options.Providers)
            {
                var name = StorageProviderNames.NameOf(provider);
                var path = Path.Combine(directory, name);
                Directory.CreateDirectory(path);
                StorageRunOptions.Current = options.ForProvider(provider);
                string line;
                var restoreFailed = false;
                try
                {
                    budget.ThrowIfExpired();
                    var host = await WithinBudget(ProviderHosts.Get(provider), budget, timeout);
                    if (host is IShapeLoadHost shapeHost)
                    {
                        var result = await ShapeLoader.Load(shapeHost, plan, catalog);
                        await ShapeLoadReport.Write(path, plan, catalog, loadAtStart, result);
                        if (options.Explain && host is IShapeExplainHost explainHost)
                        {
                            var evidence = await ShapeExplain.Run(provider, explainHost, result, catalog, plan, path);
                            explained.Add(provider, evidence);
                            restoreFailed = !evidence.StateRestored;
                            if (restoreFailed) exitCode = 1;
                            await ExplainReport.Write(path, evidence);
                            summary.Add($"- {name}: index evidence in {name}/explain.md; state restored: {evidence.StateRestored}.");
                        }
                        line = string.Create(CultureInfo.InvariantCulture, $"{name}: {result.Namespaces.Count} namespaces, {result.Events:N0} events, {result.ContentBytes:N0} content bytes, {result.MeasuredBytes:N0} measured bytes ({result.BytesPerEvent:0.00} bytes/event), {result.ElapsedSeconds:0.00} s (advisory).");
                    }
                    else
                    {
                        line = $"{name}: not supported";
                        await File.WriteAllTextAsync(Path.Combine(path, "shape-load.md"), line + Environment.NewLine);
                    }
                }
                catch (Exception error) when (error is BudgetExceededException || (error is OperationCanceledException && budget.Expired))
                {
                    line = $"{name}: budget exhausted";
                    exitCode = 4;
                }
                catch (Exception error)
                {
                    line = $"{name}: failed: {error.Message}";
                    exitCode = 1;
                }

                summary.Add($"- {line}");
                await Console.Out.WriteLineAsync(line);
                if (exitCode == 4 || restoreFailed) break;
            }
        }
        finally
        {
            await ProviderHosts.DisposeAll();
            await File.WriteAllLinesAsync(Path.Combine(directory, "shape-summary.md"), summary);
            if (options.Explain) await ExplainReport.WriteCombined(directory, plan, explained);
        }

        return exitCode;
    }

    static async Task<T> WithinBudget<T>(Task<T> work, RunBudget budget, TimeSpan timeout)
    {
        try
        {
            return await work.WaitAsync(budget.Remaining);
        }
        catch (TimeoutException) when (!work.IsCompleted)
        {
            throw new BudgetExceededException(timeout);
        }
    }
}
