// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

public partial class EncryptChangeset
{
    enum NestedSubjects
    {
        /// <summary>The subject of the document is unknown, so the owner of the values that are already there is as well.</summary>
        Never = 0,

        /// <summary>Not every silo can read nested subjects, so only a property that already has them keeps them.</summary>
        WhenPresent = 1,

        /// <summary>Every silo can read nested subjects.</summary>
        Always = 2
    }

    /// <summary>
    /// Gets whether a write must record the owner of each nested value rather than one owner for the whole top-level property.
    /// </summary>
    /// <param name="rootProperty">The name of the top-level property.</param>
    /// <param name="subject">The subject that writes.</param>
    /// <param name="defaultSubject">The subject of the document.</param>
    /// <param name="subjects">The subject map of the document.</param>
    /// <param name="nestedSubjects">When to record nested subjects.</param>
    /// <returns>True when the nested owners must be recorded.</returns>
    static bool KeepsNestedSubjects(string rootProperty, string subject, string defaultSubject, IDictionary<string, string> subjects, NestedSubjects nestedSubjects) =>
        nestedSubjects switch
        {
            NestedSubjects.Never => false,
            _ when subjects.Keys.Any(key => ReadModelSubjectPath.IsInside(rootProperty, key)) => true,
            NestedSubjects.Always => ReadModelSubjectPath.OwnerOf(rootProperty, subjects, defaultSubject) != subject,
            _ => false
        };

    /// <summary>
    /// Records the subject of the protected values a write changes, and the present owner of every other one beside them.
    /// </summary>
    /// <param name="writtenPath">The path that is written.</param>
    /// <param name="protectedPaths">The paths of the protected values in the top-level property.</param>
    /// <param name="subject">The subject that writes.</param>
    /// <param name="defaultSubject">The subject of the document.</param>
    /// <param name="subjects">The subject map to update.</param>
    static void UpdateNestedSubjects(string writtenPath, IReadOnlyList<string> protectedPaths, string subject, string defaultSubject, IDictionary<string, string> subjects)
    {
        var written = protectedPaths
            .Where(path => ReadModelSubjectPath.Contains(writtenPath, path) || ReadModelSubjectPath.Contains(path, writtenPath))
            .ToArray();
        if (written.Length == 0)
        {
            return;
        }

        // The key of the top-level property changes below, and a value without a key of its own would follow it to the wrong owner.
        foreach (var path in protectedPaths)
        {
            subjects[path] = ReadModelSubjectPath.OwnerOf(path, subjects, defaultSubject);
        }

        foreach (var replaced in subjects.Keys.Where(key => ReadModelSubjectPath.IsNested(key) && ReadModelSubjectPath.Contains(writtenPath, key)).ToArray())
        {
            subjects.Remove(replaced);
        }

        foreach (var path in written)
        {
            subjects[path] = subject;
        }

        // An older silo knows only this key.
        SetSubject(writtenPath.Split(ReadModelSubjectPath.Separator)[0], subject, defaultSubject, subjects);
    }

    NestedSubjects NestedSubjectsFor(ProjectionEventContext context, string? currentSubject)
    {
        // A join can arrive without the stored document. The subject of its event does not own what is already there.
        if (context.IsJoin && currentSubject is null)
        {
            return NestedSubjects.Never;
        }

        return NestedReadModelSubjectsFloor.IsReached(clusterReleases) ? NestedSubjects.Always : NestedSubjects.WhenPresent;
    }
}
