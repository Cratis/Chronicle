// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Provider operations scoped to one loaded benchmark target.</summary>
internal interface IShapeExplainSession
{
    /// <summary>Refreshes planner statistics if the engine needs it.</summary>
    /// <returns>The preparation task.</returns>
    Task Prepare();

    /// <summary>Issues the shape and captures its first relevant command.</summary>
    /// <param name="query">The kernel shape.</param>
    /// <param name="sample">Values from the loaded prefix.</param>
    /// <returns>The command, if issued.</returns>
    Task<CapturedShape?> Capture(ShapeQuery query, ShapeSample sample);

    /// <summary>Explains and archives a captured command.</summary>
    /// <param name="query">The captured read.</param>
    /// <param name="rawPlanPath">Destination for the unabridged plan.</param>
    /// <param name="toggle">The active counterfactual, if any.</param>
    /// <returns>Comparable plan metrics.</returns>
    Task<PlanEvidence> Explain(CapturedShape query, string rawPlanPath, IIndexToggle? toggle = null);

    /// <summary>Snapshots the target's index definitions and availability.</summary>
    /// <returns>Comparable index definitions.</returns>
    Task<IndexSnapshot> Indexes();

    /// <summary>Reads size and usage metrics for the target.</summary>
    /// <returns>The available engine metrics.</returns>
    Task<IndexStats> Usage();

    /// <summary>Prepares an index change that will be restored on disposal.</summary>
    /// <param name="variant">The requested change.</param>
    /// <param name="indexes">The affected fixture indexes.</param>
    /// <returns>The unapplied toggle.</returns>
    IIndexToggle Toggle(IndexVariant variant, CandidateIndex[] indexes);
}
