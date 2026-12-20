<!-- cratis-ai-managed: skills/cratis-screenplay-declare-slice/references/field-origins.md -->
# Field origins

## Contents

- Checking field origins

## Checking field origins

With read models, also run `screenplay <folder> --check field-origins` and read `PLAY0534` (no `--warnaserror` while `PLAY0533` remains).

It reports a read model nothing builds or a top-level field nothing fills, which plain compilation misses (skipped while source errors remain).

Map the field from an event that carries the value; `optional` does not clear it.
