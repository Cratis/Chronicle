<!-- cratis-ai-managed: skills/cratis-screenplay-model-interaction/references/row-status.md -->
# Row status

## Contents

- Showing and guarding status

## Showing and guarding status

A list's status comes from a `tone <name>` block on its query, not from the table (`cratis-screenplay-declare-slice`, Row status tones).

Show it with `column dueState label "Due"` so the words stay visible; an inline `row tone … when …` is invalid (`PLAY0110`) and a tone-driven table without the words column warns `PLAY1185`.

Guard row actions with the generated words, `enabled when item.dueState == "Overdue"`, not a clock comparison (`PLAY0344`).

The server decides the status; never use browser time.
