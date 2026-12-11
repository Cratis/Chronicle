// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// Draws ordinary and named tags at their independent configured rates.
/// </summary>
/// <param name="settings">The tag shares and vocabulary sizes.</param>
internal sealed class ShapeTags(ShapeEventSettings settings)
{
    readonly ZipfTable _tags = new(settings.TagVocabulary);
    readonly ZipfTable _names = new(settings.NamedTagNames);
    readonly ZipfTable _values = new(settings.NamedTagValues);

    /// <summary>
    /// Draws distinct ordinary tags if this event is tagged.
    /// </summary>
    /// <param name="random">The event random stream.</param>
    /// <returns>The tags in draw order.</returns>
    internal ImmutableArray<string> Tags(ShapeRandom random)
    {
        if (!random.PerMille(settings.TaggedPerMille))
        {
            return [];
        }

        var count = 1 + random.Next(settings.MaxTagsPerEvent);
        var tags = ImmutableArray.CreateBuilder<string>(count);
        while (tags.Count < count)
        {
            var tag = ShapeIdentifiers.Name("tag", _tags.Sample(random));
            if (!tags.Contains(tag))
            {
                tags.Add(tag);
            }
        }

        return tags.MoveToImmutable();
    }

    /// <summary>
    /// Draws a named tag if this event has one.
    /// </summary>
    /// <param name="random">The event random stream.</param>
    /// <returns>The named tags in draw order.</returns>
    internal ImmutableArray<ShapeNamedTag> NamedTags(ShapeRandom random) => random.PerMille(settings.NamedTaggedPerMille)
        ? [new ShapeNamedTag(ShapeIdentifiers.Name("tag-name", _names.Sample(random)), ShapeIdentifiers.Name("value", _values.Sample(random)))]
        : [];
}
