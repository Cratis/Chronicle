<!-- cratis-ai-managed: skills/cratis-screenplay-specify-outcome/references/absence-assertions.md -->
# Absence assertions

## Contents

- Asserting a null or an absence

## Asserting a null or an absence

A `then readmodel` asserting `null` for optional properties (the only ones that accept `null`) asserts an instance that still exists, and an empty `then query` is a separate check.

One specification cannot assert both presence and absence for the same read model and key, whether presence comes from `then readmodel` or a read-model `then query` `result` (`PLAY0273`).
