<!-- cratis-ai-managed: skills/cratis-engineering-decision-record/references/decision-pitfalls.md -->
# Decision record pitfalls

## What breaks

- **Governance ceremony before user clarity.** Asking someone to choose between
  unexplained policy labels, approve an issue plan they already asked to
  implement, or name a decider before explaining the durable decision transfers
  the agent's interpretation burden to the user.
- **A role in the `decider` field.** "The architecture team decided" names
  nobody who can be asked what they meant or who can supersede it. The record
  reads as authority but resolves to no one.
- **Decision text edited in place.** The next reader sees text nobody ever
  agreed to, and the people who relied on the old wording have no way to tell
  what changed. This is the failure that makes the decision folder
  untrustworthy, because it is invisible.
- **A missing backlink after whole replacement.** The old Markdown record
  still reads as accepted after the whole successor is accepted. Whoever
  arrives from a search or an old citation follows a decision that was replaced.
- **The old record marked `superseded` while its successor is still proposed.**
  Nothing is in force for those paths until a verdict arrives, and a returned
  or rejected successor leaves the old choice voided by nobody.
- **Retiring terms that still bind.** In Markdown, keep a partially replaced
  predecessor `accepted` with a dated banner. In Direct, the predecessor is
  replaced in full; copy still-binding terms and scope into the successor.
- **`stage: verified` set on a green build.** Compilation proves it builds, not
  that the decision was carried out. The stage then lies about the only thing it
  exists to say.
- **A ruling that stayed in chat.** It binds the next change and nobody can find
  it. The symptom is the same argument being had a second time, with a different
  outcome.
- **One record settling three questions.** Replacing one choice now risks
  discarding or obscuring the other two. Keep independently changeable choices
  in separate records.
- **An `applies-to` that matches nothing.** Check new globs against real paths.
  Escalate a mismatch between an accepted record's prose and its scope instead
  of treating it as permission to proceed.
- **A partial consult reported as zero.** An index can be stale, prose-only
  records can still bind, and Direct may have more pages or be unreachable.
  Report what was checked and distinguish incomplete coverage from no matches.
- **A duplicate for a Direct return.** A submission with no id is corrected and
  sent again with a new key. A persisted `returned` record is revised by its
  proposer, not recreated.
