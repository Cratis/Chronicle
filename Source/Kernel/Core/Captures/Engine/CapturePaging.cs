// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine;

/// <summary>
/// Represents how a capture finds the next page of an HTTP source, as the <c language="text">paging</c> setting declares it:
/// <c language="text">url &lt;path&gt;</c>, <c language="text">token &lt;path&gt; as &lt;parameter&gt;</c> or <c language="text">link</c>.
/// </summary>
/// <param name="Style">The <see cref="CapturePagingStyle"/>.</param>
/// <param name="Path">The dot-separated path in the response holding the next page's URL or token.</param>
/// <param name="Parameter">The query parameter a token is sent as.</param>
public record CapturePaging(CapturePagingStyle Style, string Path = "", string Parameter = "")
{
    /// <summary>
    /// Gets the text declaring no paging.
    /// </summary>
    public static readonly CapturePaging None = new(CapturePagingStyle.None);

    /// <summary>
    /// Try to parse the value of the paging setting.
    /// </summary>
    /// <param name="expression">The expression, such as 'url paging.next', 'token meta.cursor as cursor' or 'link'.</param>
    /// <param name="paging">The parsed paging; <see cref="None"/> when the expression is empty.</param>
    /// <param name="problem">Why the expression is not valid; empty when it is.</param>
    /// <returns>True when the expression is valid, false when not.</returns>
    public static bool TryParse(string? expression, out CapturePaging paging, out string problem)
    {
        paging = None;
        problem = string.Empty;
        if (string.IsNullOrWhiteSpace(expression))
        {
            return true;
        }

        var words = expression.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        switch (words[0].ToLowerInvariant())
        {
            case "link" when words.Length == 1:
                paging = new(CapturePagingStyle.Link);
                return true;
            case "url" when words.Length == 2:
                paging = new(CapturePagingStyle.Url, words[1]);
                return true;
            case "token" when words.Length == 4 && words[2].Equals("as", StringComparison.OrdinalIgnoreCase):
                paging = new(CapturePagingStyle.Token, words[1], words[3]);
                return true;
            default:
                problem = $"'{expression}' is not a valid paging - use 'url <path>', 'token <path> as <parameter>' or 'link', e.g. 'url paging.next'";
                return false;
        }
    }
}
