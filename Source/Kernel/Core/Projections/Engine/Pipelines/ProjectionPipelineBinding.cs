// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.ReadModels;

namespace Cratis.Chronicle.Projections.Engine.Pipelines;

/// <summary>Associates a live pipeline with the compiled graph it actually owns.</summary>
/// <param name="Projection">The pipeline's compiled graph.</param>
/// <param name="Pipeline">The pipeline which owns buffered work for that graph.</param>
public record ProjectionPipelineBinding(IProjection Projection, IProjectionPipeline Pipeline)
{
    readonly object _gate = new();
    long _observedActivity = Pipeline.GetActivity();
    DateTimeOffset? _idleSince;

    /// <summary>Gets the definition fingerprint captured when the pipeline was created.</summary>
    public string Fingerprint { get; } = Projection.DefinitionFingerprint;

    /// <summary>Gets the read model definition captured when the pipeline was created. The pipeline's sink is bound to it.</summary>
    public ReadModelDefinition ReadModel { get; } = Projection.ReadModel;

    /// <summary>Gets or sets whether the idle sweep released this binding.</summary>
    internal bool Swept { get; set; }

    /// <summary>Gets or sets whether the binding was evicted explicitly, so it is no longer the current pipeline of its key.</summary>
    internal bool Evicted { get; set; }

    /// <summary>Gets or sets whether a hard reset discarded this binding, so it must never become discoverable again.</summary>
    internal bool Discarded { get; set; }

    /// <summary>Determines whether the pipeline was created from the same definitions as a compiled graph.</summary>
    /// <param name="projection">The compiled graph.</param>
    /// <returns>True when neither the projection's nor the read model's definition differs.</returns>
    internal bool IsFor(IProjection projection) =>
        Fingerprint == projection.DefinitionFingerprint &&
        (ReferenceEquals(ReadModel, projection.ReadModel) || ReadModelDefinitions.AreEqual(ReadModel, projection.ReadModel));

    /// <summary>
    /// Observes the pipeline and reports whether it has shown no activity since the previous observations for at least the timeout.
    /// </summary>
    /// <param name="now">The current time.</param>
    /// <param name="timeout">How long the pipeline must have been inactive.</param>
    /// <returns>True when the pipeline has been idle for the timeout.</returns>
    internal bool IsIdle(DateTimeOffset now, TimeSpan timeout)
    {
        lock (_gate)
        {
            var activity = Pipeline.GetActivity();
            if (activity != _observedActivity || _idleSince is null)
            {
                _observedActivity = activity;
                _idleSince = now;
                return false;
            }

            return now - _idleSince.Value >= timeout;
        }
    }
}
