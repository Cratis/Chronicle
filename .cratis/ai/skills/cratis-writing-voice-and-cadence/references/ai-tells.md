<!-- cratis-ai-managed: skills/cratis-writing-voice-and-cadence/references/ai-tells.md -->
# AI-associated writing patterns

## Contents

- Running the checks
- Lexical
- Syntactic
- Structural
- Tonal

Every check below finds a passage to reread. The thresholds are editorial
starting points, not authorship tests. Read How the checks behave in `SKILL.md`
before using the catalog: it holds the reporting, threshold, batch and limitation rules
these checks follow. Read [pattern evidence](pattern-evidence.md) for which part of each
pattern rests on a study, a guide or editorial judgment.

## Running the checks

- Keep the original text of each piece, with file, line and character offsets. Match the
  lexical, syntactic and tonal patterns against a prose view that leaves out front matter,
  fenced and inline code, URLs, block quotes and quoted strings, because code and quotations
  aren't prose the writer chose. Map every match back to its original offset.
- N3 uses the same prose filter with inline quotation marks and their contents retained.
  Keep their spans so commands quoted as examples can be ignored.
- Some checks need what the prose view leaves out, so they read the original. L4 looks for a
  link, citation or named source in the original sentence. T3 classifies the original first
  sentence, backtick spans and calls included. L1, L5 and T5 read the original sentence to
  decide whether it has a number, identifier or code. N5 compares the complete before and
  after versions.
- Treat straight (`'`) and curly (`’`) apostrophes alike. Patterns that depend on a
  contraction or possessive use `['’]`. A check that normalizes apostrophes does it in a
  comparison copy and keeps the original text and offsets.
- Patterns are JavaScript regular expressions. Use the `i` flag unless the entry says
  otherwise, `g` to count, `m` for line-anchored patterns, and `u` where noted.

## Lexical

### L1. Inflated significance

Words that assert importance without showing any: *pivotal*, *groundbreaking*,
*transformative*, *game-changing*, *a testament to*, *plays a key role*.

```text
\b(?:pivotal|groundbreaking|transformative|revolutioni[sz](?:e|es|ed|ing)|game[- ]chang(?:er|ers|ing)|(?:a |stands as a )?testament to|plays? an? (?:key|vital|crucial|pivotal|central) role)\b
```

Flag two or more in one piece, or one in a sentence with no number, identifier or named
thing nearby. Replace the word with what it was pointing at: the behavior, the measurement,
the decision, and how far it reaches.

### L2. Abstract scene-setting

Openings that set a stage nobody asked for: *in today's fast-paced world*, *the evolving
landscape*, *tapestry*, *the realm of*, *paradigm shift*.

```text
\b(?:(?:ever-?)?(?:evolving|changing|shifting) landscape|in today['’]?s (?:fast-paced|digital|modern|ever-changing) world|tapestry|(?:in|into) the realm of|paradigm shift)\b
```

Flag any match in the first two sentences, or the same phrase in two or more pieces of a
batch. Start instead with the engineering question or the symptom somebody saw.

Fixtures: the pattern matches "In today's digital world" and "In today’s digital world",
and does not match "Today’s release fixes the importer".

### L3. Polished filler verbs and adjectives

Words like *delve*, *robust*, *unlock* and *streamline* can stand in for
a specific action or result. The word alone proves nothing.

```text
\b(?:delv(?:e|es|ed|ing)|underscor(?:e|es|ed|ing)|showcas(?:e|es|ed|ing)|robust(?:ly|ness)?|seamless(?:ly)?|leverag(?:e|es|ed|ing)|unlock(?:s|ed|ing)?|elevat(?:e|es|ed|ing)|empower(?:s|ed|ing)?|streamlin(?:e|es|ed|ing))\b
```

Count per 1,000 words and show every match in context. Starting default: flag three or more
per 1,000 words, or one stem that recurs across three or more pieces in a batch. Use the
direct verb and its object: "runs this query", "fails on replay". Leave a term alone when it
carries its technical meaning, as in robust statistics or a lever in a physical system.

### L4. Unattributed consensus

*Experts say*, *studies show*, *developers want*, *everyone knows*.

```text
\b(?:experts|studies|research|developers|engineers|everyone|many (?:people|teams)|most (?:people|teams|developers))\s+(?:say|says|show|shows|agree|know|want|believe|suggest|suggests)\b
```

Flag any match whose sentence has no link, citation or named source. Name the study, the
survey question and its population, or present the point as the author's opinion.

### L5. Empty assurances

*Easy*, *simple*, *secure*, *production-ready*, *best-in-class*, *blazing fast*.

```text
\b(?:easy|easily|simple|simply|effortless(?:ly)?|secure|production[- ]ready|best[- ]in[- ]class|enterprise[- ]grade|blazing(?:ly)?[- ]fast)\b
```

Flag when the sentence has no prerequisite, version, threat model or comparison. Describe the
path that was actually verified and where it stops working. Any claim of security or
readiness also has to clear the owning product's claim review; rewording doesn't.

## Syntactic

### S1. Corrective tail and reflexive contrast

A sentence that ends by correcting itself ("…, not a fresh count."), the "not only X but Y"
frame, the "It's not X, it's Y" reflex, and "rather than" doing the same job.

```text
,\s+not\s+[^,.;:!?]{1,40}[.!?]
\bnot\s+(?:only|just|merely)\b[^.!?]{1,80}\bbut\b
\b(?:it|this|that)(?:'s|’s|\s+is)\s+not\b[^.!?,;:—–]{1,60}[,;:—–.]\s*(?:it|this|that)(?:'s|’s|\s+is)\b
\brather\s+than\b
```

Starting default: flag two or more in a piece under 300 words, four or more per 1,000 words
in longer ones, or the same construction closing a paragraph in five or more pieces of a
batch. State what the thing does first. Keep a contrast when the reader would otherwise
confuse the two things.

### S2. Balanced semicolon and em-dash pivot

Two clauses of equal weight on either side of a semicolon, and a dash that swings into a
short closing clause.

```text
\b\w+;\s+[a-z]
(?:\s?[—–]\s?|\s--\s)[^—–.!?\n]{1,40}[.!?](?=\s|$)
```

Presence means nothing; people use both. Compare density and position across the batch.
Flag three or more in one short piece, or the same construction in the last sentence of a
paragraph in more than half the batch. Replace it with the connective that says what the
relationship is: because, so, unless, which means.

### S3. Participial tails and noun stacks

A sentence that trails a ", making it…" clause, and runs of nominalizations: "the
implementation of the normalization of the configuration".

```text
,\s+(?!(?:including|according|during|following|regarding|depending|assuming|using|excluding|starting)\b)\w{3,}ing\b
\b\w{3,}(?:tion|sion|ment|ity|ance|ence|ness)s?\b
```

Flag a piece where more than a third of sentences end in a participial tail. Count the second
pattern per sentence and flag sentences with four or more. Put the actor and the action in a
finite verb and keep the technical terms that matter.

### S4. Reflexive triplets and mirrored clauses

Three parallel items where the thought had one or two, and runs of sentences built to the
same template.

```text
\b[\w'-]+(?:\s+[\w'-]+){0,2},\s+[\w'-]+(?:\s+[\w'-]+){0,2},?\s+(?:and|or)\s+[\w'-]+
```

The pattern is noisy by design. Flag three or more triplets in a piece under 500 words, or
one in each of three adjacent paragraphs. For mirrored clauses, split into sentences and flag
three consecutive sentences that start with the same word, or whose word counts sit within
two of each other. Keep every item that is independently useful and cut the ceremonial third.

### S5. Punchline fragment

A two- or three-word sentence landing a slogan: "They run." "Every time."

No regex. Split paragraphs into sentences on `(?<=[.!?])\s+`, then flag sentences of one to
three words that end a paragraph or follow a sentence of twelve words or more. Skip headings,
list items and code. Flag two or more in a piece, or a paragraph-final fragment in three or
more pieces of a batch. Fold the point into the sentence it punctuates, or cut it if that
sentence already made it.

### S6. Self-answered questions, signposts and pointer sentences

"Why bother? Because…", "Here's the thing", "That's the X. Here's the Y.", "Let's dive in",
and "That is what X is for" standing in for an explanation.

```text
\?\s+(?:Because|Simple|Easy|Here(?:'s|’s| is)|The answer|It turns out|Turns out)\b
\b(?:Here(?:'s|’s| is) (?:the (?:thing|kicker|catch|twist|deal|point)|why|how|what)|Let(?:'s|’s| us) (?:dive|break (?:it|this) down|unpack))\b
\bThat(?:'s|’s| is) the [\w-]+\.\s+Here(?:'s|’s| is)\b
\bthat(?:'s|’s| is) (?:exactly )?what [^.!?]{1,40}\b(?:is|are) for\b
```

The third pattern is case-sensitive. One self-answered question can be fine. Flag two or more
per piece, or the same signpost in three or more pieces of a batch. Ask a question only when
it is still open; otherwise give the answer.

## Structural

T1–T3 describe individual pieces and flag only batch concentration. T4 runs per piece;
T5 and T6 run both per piece and across a batch.

### T1. One shape for every piece

For each piece, record paragraph count, word or character count, and the word count of each
paragraph. Compute the coefficient of variation of paragraph length (standard deviation
divided by mean).

Report each piece's figures as a description, not a flag. Don't flag a piece for where it
falls in a ranking: ranking any batch produces a bottom group, even when the writing is
varied and suits its purpose.

Flag only concentration across comparable pieces, and report it with its denominator, for
example "7 of 10 pieces have four paragraphs". The starting defaults are uncalibrated:

- one paragraph count covers at least 70% of eligible pieces;
- at least 70% of eligible pieces fall within 10% of the batch's median word count while
  their subjects clearly differ. Flag this one for manual review.

Let the argument decide the shape. Don't pick a new target shape.

### T2. Flat sentence length

Compute the standard deviation of sentence length in words for each piece and report it as a
description, not a flag. Exclude short reference entries and step lists, which are
legitimately even. Omit pieces with no sentences left from this check's denominator.
Flag the batch when at least 70% of eligible pieces have a standard deviation under five
words. There is no correct number.

### T3. One opening for every piece

Classify each piece's first sentence, in this order:

- number: the first token contains a digit
- question: the sentence ends with `?`
- identifier: contains a backtick span, a `Name()` call or a CamelCase word
- direct address: starts with `You`, `Your` or `If you`, or with an imperative verb (manual)
- abstract assertion: matches `^(?:A|An|The)\s+\w+(?:\s+\w+)?\s+(?:is|are|can|needs?|has|should|will)\b`
- event or problem: anything else, confirmed by a reader

Flag the batch when one class covers at least 60% of eligible pieces, or when three or more
pieces share their first two words. Open with a documented event, task or decision. A concrete
opening doesn't mean an invented scene or a dense string of identifiers. Use only the detail
the reader needs to understand the problem.

### T4. Bold-label bullets, takeaway blocks and emoji bullets

```text
^\s*(?:[-*+]|\d+\.)\s+\*\*[^*\n]+\*\*
^\s*(?:#{1,6}\s*|\*\*)?(?:Key takeaways?|Takeaways?|TL;?DR|The bottom line|Why (?:this|it) matters)\b
^\s*(?:[-*+]\s+)?\p{Extended_Pictographic}
```

Use `m` for all three and `u` for the third. Flag three or more consecutive bold-label
bullets where each label is followed by a sentence of prose, any takeaway block in a piece
under 800 words, and emoji-prefixed bullets as a separate count. Reference lists, glossaries
and option tables are legitimate uses and are exempt. Use a list for a real procedure or
comparison and paragraphs for an argument.

### T5. Summary or maxim close

Apply to the first line of the last paragraph:

```text
^(?:In (?:summary|conclusion|short)|To (?:sum up|summarize|conclude)|Overall|Ultimately|All in all|The (?:lesson|takeaway|bottom line)(?: here)? is)\b
```

Also flag a last sentence of twelve words or fewer that has no digit, identifier or code and
shares two or more content words with the first paragraph: that is usually a restatement
dressed as a maxim. Flag the batch when summary or maxim closes appear in at least 50% of
eligible pieces.
End on a result, a real limit, the next step, or a question the author wants answered.

### T6. Labeled caveat at the end

A limitation parked in its own closing paragraph: "One honest limit:".

```text
^(?:(?:One|A|The)\s+(?:(?:honest|important|real|big|key)\s+)?(?:limit|limitation|caveat|note|warning)|Caveat|Limitation|Note)s?\b[^:\n]{0,20}:
```

Flag any match in the last paragraph, and the batch when three or more pieces end this way.
Put the limit beside the behavior it qualifies: "On macOS and Linux, the installer…".
Keep an important warning before the affected action, not buried in a subordinate clause.
Never delete a consequential limit to improve the ending. Internal proof notes belong in
the private change or review record; keep decision-relevant evidence visible.

## Tonal

### N1. Generic optimism and absolute certainty

```text
\b(?:always|never|guaranteed?|every time|zero[- ](?:risk|downtime|config(?:uration)?)|thrilled|excited to|delighted|incredible|amazing|world[- ]class|next[- ]level|cutting[- ]edge|state[- ]of[- ]the[- ]art)\b|100%
```

Flag clusters of two or more in a paragraph and every absolute that isn't backed by a source.
"Never" and "always" are often real limits; check N5 before touching one. State what was
observed, what is uncertain, and which cases aren't supported.

### N2. Synthetic first-person experience

Confessions, lessons learned the hard way, and customer anecdotes.

```text
\b(?:I|we)\s+(?:was|were)\s+wrong\b|\b(?:I|we)\s+learned\s+(?:this\s+)?the\s+hard\s+way\b|\b(?:a|one of our)\s+(?:customers?|clients?|users?)\s+(?:told|asked|said|called|emailed)\b|\b(?:last|this)\s+(?:week|month|year),?\s+(?:I|we)\b
```

This isn't a language judgment. Every match goes to the named author, who confirms it
happened and points to something inspectable: the issue, the commit, the message. If they
can't, the passage is removed or labeled as a hypothetical.

### N3. Engagement bait

Match in the prose view that retains inline quotes. Don't match across removed material.
Ignore candidates that start inside an inline quotation: quoted examples aren't requests.
An apostrophe inside a word isn't a quote delimiter. A quoted reply word is allowed when
the call to comment is outside the quote.

```text
\b(?:comment\s+(?:\w+|"\w+"|“\w+”|'\w+'|‘\w+’)\s+(?:below|if)\b|agree\?|repost\s+if|tag\s+(?:someone|a\s+(?:friend|colleague))|who\s+else\b[^?\n]*\?|let\s+me\s+know\s+in\s+the\s+comments|thoughts\?)
```

Flag every remaining match and review the intent. A closing question can be genuine; a
request to react isn't. Invite a specific counterexample, or ask something the author needs
answered.

Fixtures for the filter and pattern together:

| Input | Expected |
| --- | --- |
| `Comment "ready" below.` | Flag the call to comment |
| `Comment ‘ready’ below.` | Flag the call to comment |
| `The guide uses “Comment 'ready' below.” as an example.` | No flag: the call is quoted |
| `> Comment "ready" below.` | No flag: block quote |
| `` The test prints `Comment "ready" below.` `` | No flag: inline code |

### N4. Review language in the copy and writer-protecting hedges

Evidence, verification and approval wording that belongs in the review record, and stacked
qualifiers that protect the writer without informing the reader.

```text
\b(?:verified (?:against|by|in)|as (?:approved|reviewed)|(?:the )?evidence (?:shows|suggests|indicates)|per (?:the )?review|this has been (?:checked|validated))\b
\b(?:may|might|could|potentially|possibly|arguably|somewhat|in some cases|to some extent|it appears|it seems)\b
```

Flag every match of the first pattern. Count the second per sentence and flag two or more in
one sentence. Move internal review residue and records of what was verified to the private change
or review record, not the public closing paragraph. Keep decision-relevant evidence and a
true qualifier that changes what the reader does or expects.

### N5. Meaning lost in the edit

This check compares a passage before and after rewriting. Run it on every rewrite, including
passages nothing flagged.

```text
\b(?:not|no|never|only|unless|until|without|except|may|might|must|cannot|can['’]t|won['’]t|don['’]t|doesn['’]t|isn['’]t|aren['’]t)\b
```

Run it on the complete original of both versions, never the prose view: the identifiers and
quoted values it compares sit in code spans and quotation marks. Extract from each version:
identifiers (backtick spans, CamelCase words, dotted names, paths), quoted values, numbers
(`\d+(?:[.,]\d+)*%?`, so a sentence-ending period isn't part of the number), and the
negation, limiter and modal words above. Normalize curly apostrophes to straight ones in the
extracted words, so a change of apostrophe style alone isn't reported. Flag any item present
before and missing after, and any number or identifier that appears only after. A person
then reads each flagged pair for meaning; counts can't show that "there is no need to" has
become "without needing to". Tokens and counts are flags, not
immutable wording. Compare propositions, polarity, quantities, necessary identifiers and
consequential limits, including causal roles, sequence and concurrency. Relocate a limit
beside its behavior or a warning before the affected action without weakening it; move
internal proof notes to the private record, not out of the evidence altogether.

Run these fixtures before relying on the check. Each pair must give the result shown.

| Before | After | Expected |
| --- | --- | --- |
| The installer doesn't support Windows. | The installer supports Windows. | Flag: `doesn't` missing after |
| The installer doesn’t support Windows. | The installer supports Windows. | Flag: `doesn't` (normalized) missing after |
| The installer doesn’t support Windows. | The installer doesn't support Windows. | No flag |
| The installer doesn’t support Windows yet. | The installer doesn’t support Windows. | No flag: `yet` isn't a token, so the claim check decides whether the dropped promise matters |
| Retries stop after 3 attempts. | Retries stop after 5 attempts. | Flag: `3` missing, `5` only after |
| The cap is 1,000. | A 1,000 cap applies. | No flag |
