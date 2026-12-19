---
applyTo: "**/*"
paths:
  - "**/*"
profile: cratis/direct
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/direct.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Start work in Cratis Direct

Apply these instructions only when the repository selects `cratis/direct`.

- Start new work as a Cratis Direct story with `cratis-direct-start-work` so the work is planned and delivered through its journey, not started ad hoc.
- Implement only work Cratis Direct hands out; follow `cratis-engineering-work-in-direct` so delivery stays within the session's authority.
- Leave marking stories ready and giving verdicts to a person, who decides what is ready or binding.
- Keep decision records in Cratis Direct, not in files: read those in force before changing what they govern, propose a decision or a successor through Direct, and leave every verdict to a person (`cratis-direct-decision-records`). Under this profile that overrides the Markdown steps of `cratis-engineering-decision-record` (writing, accepting, advancing or superseding a record file), because a decision folder the repository registers is a copy Direct syncs, not the record.
- Never give a verdict by editing a record file's `status`. A file a person writes in the folder is a proposal Direct imports; name it `<id>-<slug>.md` with its state in front matter only, because Direct writes that name back and never renames a file when a verdict is given.
