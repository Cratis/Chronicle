// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;

namespace Cratis.Chronicle.CodeAnalysis.Analyzers;

/// <summary>
/// Locates event property references in a C# projection template without treating text or literals as references.
/// </summary>
static class TemplatePropertyReferences
{
    /// <summary>Reads the property paths inside the interpolation holes of a template.</summary>
    /// <param name="template">The template argument from the C# API.</param>
    /// <returns>The event property paths used by the mapping.</returns>
    internal static IEnumerable<string> Read(string template)
    {
        var start = 0;
        while (template.IndexOf("${", start, StringComparison.Ordinal) is var open && open >= 0)
        {
            var quoted = false;
            var end = open + 2;
            for (; end < template.Length; end++)
            {
                if (template[end] == '"')
                {
                    quoted = !quoted;
                }
                else if (template[end] == '}' && !quoted)
                {
                    break;
                }
            }

            if (end == template.Length)
            {
                yield break;
            }

            var part = template.Substring(open + 2, end - open - 2).Trim();
            if (part.Length > 0 && part[0] != '$' && part[0] != '"' && !char.IsDigit(part[0]) &&
                part != "true" && part != "false" && part != "True" && part != "False")
            {
                yield return part;
            }

            start = end + 1;
        }
    }
}
