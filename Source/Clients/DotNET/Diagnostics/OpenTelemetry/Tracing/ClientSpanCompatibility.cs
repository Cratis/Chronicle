// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Traces;

namespace Cratis.Chronicle.Diagnostics.OpenTelemetry.Tracing;

/// <summary>
/// Starts client spans using precomputed operation names and attribute keys.
/// </summary>
internal static class ClientSpanCompatibility
{
    /// <summary>
    /// Starts an operation only when its source has listeners.
    /// </summary>
    /// <typeparam name="T">The owner of the span.</typeparam>
    /// <param name="source">The activity source.</param>
    /// <param name="definition">The precomputed operation metadata.</param>
    /// <param name="names">The selected naming mode.</param>
    /// <param name="values">The operation's attribute values.</param>
    /// <param name="parentContext">The explicit parent, or default to use the ambient context.</param>
    /// <returns>The activity scope, or a shared empty scope when nobody listens.</returns>
    internal static IActivityScope<T> Start<T>(IActivitySource<T> source, ClientSpanDefinition definition, ClientSpanNames names, ClientSpanValues values, ActivityContext parentContext = default)
    {
        if (source?.ActualSource is not { } actualSource || !actualSource.HasListeners()) return EmptyScope<T>.Instance;

        return names == ClientSpanNames.Convention
            ? StartConvention<T>(actualSource, definition, values, parentContext)
            : StartLegacy<T>(actualSource, definition, values, parentContext);
    }

    /// <summary>
    /// Parses a delivered W3C parent, falling back to the ambient context when absent or malformed.
    /// </summary>
    /// <param name="traceParent">The delivered W3C trace parent.</param>
    /// <returns>The remote parent context, or default when the value cannot be parsed.</returns>
    internal static ActivityContext ParseDeliveryParent(string? traceParent) =>
        HasDelimiters(traceParent) && ActivityContext.TryParse(traceParent, traceState: null, isRemote: true, out var context) ? context : default;

    /// <summary>
    /// Validates the field separators before parsing the trace parent.
    /// </summary>
    /// <param name="traceParent">The delivered W3C trace parent.</param>
    /// <returns>Whether the expected separators are present.</returns>
    static bool HasDelimiters(string? traceParent) =>
        traceParent is { Length: 55 } && traceParent[2] == '-' && traceParent[35] == '-' && traceParent[52] == '-';

    static ActivityScope<T> StartLegacy<T>(ActivitySource source, ClientSpanDefinition definition, ClientSpanValues values, ActivityContext parentContext)
    {
        var activity = source.StartActivity(definition.LegacyName, definition.Kind, parentContext);
        values.SetTags(activity, definition.LegacyKeys);
        if (values.EventSourceId is { } id) activity?.SetTag("event_source_id", id);
        return new ActivityScope<T>(activity);
    }

    static ActivityScope<T> StartConvention<T>(ActivitySource source, ClientSpanDefinition definition, ClientSpanValues values, ActivityContext parentContext)
    {
        var tags = values.SamplingTags(definition.ConventionKeys);
        if (definition.ObserverType is { } observerType) tags.Add(WellKnownTelemetryAttributes.ObserverType, observerType);
        var activity = source.StartActivity(definition.ConventionName, definition.Kind, parentContext, tags: tags);
        values.SetTags(activity, definition.LegacyKeys);
        if (values.EventSourceId is { } id)
        {
            activity?.SetTag("event_source_id", id);
            activity?.SetTag(WellKnownTelemetryAttributes.EventSourceId, id);
        }
        return new ActivityScope<T>(activity);
    }

    /// <summary>
    /// Holds one reusable empty scope per owner rather than allocating one at each disabled span start.
    /// </summary>
    /// <typeparam name="T">The owner of the span.</typeparam>
    static class EmptyScope<T>
    {
        /// <summary>
        /// The reusable empty scope.
        /// </summary>
        internal static readonly IActivityScope<T> Instance = new ActivityScope<T>(null);
    }
}
