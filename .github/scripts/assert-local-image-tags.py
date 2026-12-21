# Copyright (c) Cratis. All rights reserved.
# Licensed under the MIT license. See LICENSE file in the project root for full license information.

"""Keep local kernel builds from shadowing registry images (#3795).

Docker prefers a local image to a registry image with the same tag. Local builds must use
local-only Chronicle tags, and integration defaults must name an image a local build produces.
"""

import html
import os
from pathlib import Path
import re
import sys

PRUNED = {".git", "node_modules", "bin", "obj", ".ai-work"}
MSBUILD = {".csproj", ".proj", ".props", ".targets"}
BUILD = re.compile(r"docker\s+(?:buildx\s+)?build\b[^\n]*?\s(?:-t|--tag)\s+(\S+)")
STAMP = re.compile(r'<AssemblyMetadata\b(?=[^>]*\bInclude="Cratis\.Chronicle\.LocalImage")[^>]*\bValue="([^"]*)"')
REFERENCE = re.compile(r"\$\(([A-Za-z_][A-Za-z0-9_.-]*)\)")
OVERRIDE = "$(CRATIS_CHRONICLE_LOCAL_IMAGE)"
DEFAULT = re.compile(r'GetEnvironmentVariable\(\s*"CRATIS_CHRONICLE_LOCAL_IMAGE"\s*\)\s*\?\?\s*"([^"]+)"')


def normalise(reference):
    """Treat Docker Hub's explicit prefixes and implicit latest tag as equivalent."""
    for prefix in ("docker.io/", "index.docker.io/"):
        if reference.startswith(prefix):
            reference = reference[len(prefix):]
            break
    if ":" not in reference.rsplit("/", 1)[-1]:
        reference += ":latest"
    return reference


def published(reference):
    """Only local or local-* tags are safe for the published Chronicle repository."""
    repository, tag = normalise(reference).rsplit(":", 1)
    return repository == "cratis/chronicle" and not (tag == "local" or tag.startswith("local-"))


def definitions(content):
    """Collect `<Name>value</Name>` MSBuild property definitions, in file order."""
    found = {}
    for match in re.finditer(r"<([A-Za-z_][A-Za-z0-9_.-]*)\b[^>]*>([^<]*)</\1>", content):
        found.setdefault(match[1], []).append(match[2].strip())
    return found


def resolve(reference, local, shared, depth=5):
    """Expand simple $(Name) references from the same file first, then from a single repo-wide value."""
    def replace(match):
        candidates = [value for value in local.get(match[1], []) if value and value != OVERRIDE]
        if not candidates:
            distinct = {value for value in shared.get(match[1], []) if value and value != OVERRIDE}
            candidates = list(distinct) if len(distinct) == 1 else []
        return candidates[0] if candidates else match[0]

    for _ in range(depth):
        if "$(" not in reference:
            break
        expanded = REFERENCE.sub(replace, reference)
        if expanded == reference:
            break
        reference = expanded
    return reference


def unsafe(reference):
    """Judge a reference that still has MSBuild syntax by its literal prefix."""
    prefix = reference.split("$(", 1)[0]
    if ":" not in prefix:
        return True
    repository, tag = prefix.rsplit(":", 1)
    return repository == "cratis/chronicle" and not tag.startswith("local-")


def build_references(path, content, shared):
    """Read local shell builds and resolve MSBuild properties from the build files."""
    if path.suffix == ".sh":
        commands = [line for line in content.splitlines() if not line.lstrip().startswith("#")]
    else:
        commands = [html.unescape(command) for command in re.findall(r'Command="([^"]*)"', content)]
    local = definitions(content)
    for command in commands:
        for match in BUILD.finditer(command):
            reference = match[1].strip("\"'")
            if path.suffix in MSBUILD:
                reference = resolve(reference, local, shared)
            yield reference


def scan(root):
    """Count inspected source files and collect producers and runtime defaults, excluding outputs."""
    producers, defaults, stamps = [], [], []
    readers = False
    files = 0
    contents = []

    def walk_error(error):
        raise error

    for directory, directories, names in os.walk(root, onerror=walk_error):
        directories[:] = sorted(name for name in directories if name not in PRUNED)
        for name in sorted(names):
            path = Path(directory) / name
            if path.suffix not in MSBUILD | {".sh", ".cs"}:
                continue
            files += 1
            contents.append((path, path.relative_to(root), path.read_text(encoding="utf-8")))

    shared = {}
    for path, _, content in contents:
        if path.suffix in MSBUILD:
            for name, values in definitions(content).items():
                shared.setdefault(name, []).extend(values)
    for path, relative, content in contents:
        if path.suffix == ".cs":
            defaults.extend((relative, match[1]) for match in DEFAULT.finditer(content))
            readers = readers or '"Cratis.Chronicle.LocalImage"' in content
        else:
            producers.extend((relative, reference) for reference in build_references(path, content, shared))
            if path.suffix in MSBUILD:
                stamps.extend((relative, match[1]) for match in STAMP.finditer(content))
    return files, producers, defaults, stamps, readers


def main(argv):
    """Return 0 for a verified tree, 1 for violations, or 2 when unable to vouch."""
    root = Path(argv[1]) if len(argv) > 1 else Path(__file__).resolve().parents[2]
    try:
        files, producers, defaults, stamps, readers = scan(root)
    except (OSError, UnicodeError) as error:
        print(f"cannot vouch: {error}", file=sys.stderr)
        return 2

    violations = []
    resolved = {normalise(reference) for _, reference in producers if "$(" not in reference}
    for path, reference in producers + defaults:
        if "$(" in reference:
            if unsafe(reference):
                violations.append((path, reference, "unresolvable image property"))
        elif published(reference):
            violations.append((path, reference, "local Chronicle images must use local or local-* tags"))
    for path, reference in defaults:
        if normalise(reference) not in resolved:
            violations.append((path, reference, "no local build produces it"))
    for path, value in stamps:
        if value != "$(LocalImageName)":
            violations.append((path, value, "the stamped image must be $(LocalImageName)"))
    if stamps and not readers:
        violations.append((stamps[0][0], stamps[0][1], "nothing reads the stamped image"))
    for path, reference, reason in violations:
        print(f"{path}: {reference}: {reason}", file=sys.stderr)
    if not producers or not (defaults or stamps):
        print(
            f"cannot vouch: found {len(producers)} docker build producers, {len(defaults)} runtime defaults and {len(stamps)} stamps",
            file=sys.stderr,
        )
        return 2
    if violations:
        return 1

    msbuild = sum(path.suffix in MSBUILD for path, _ in producers)
    print(
        f"Checked {files} files: {len(producers)} docker build producers "
        f"({msbuild} MSBuild, {len(producers) - msbuild} shell), "
        f"{len(defaults) + len(stamps)} CRATIS_CHRONICLE_LOCAL_IMAGE defaults "
        f"({len(defaults)} literal, {len(stamps)} stamped); 0 claim a published tag."
    )
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
