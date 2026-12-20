<!-- cratis-ai-managed: skills/cratis-writing-voice-and-cadence/references/pattern-evidence.md -->
# Pattern evidence

## Contents

- Evidence weight
- What each pattern rests on
- Human judgment of authorship
- Aggregate differences between human and model text
- Vendor prevalence figures
- Practitioner guides
- Headline and opening evidence
- Responses to AI assistance
- Platform statements

Read this before citing evidence for a flag or arguing about how strong it is. The scanning
instructions stay in the [pattern catalog](ai-tells.md); the policy for using flags is How
the checks behave in `SKILL.md`. Nothing here lets a flag classify one piece of writing.

## Evidence weight

- **Study**: a verified study found the pattern elevated in model text, in aggregate, in a
  specific genre. It still cannot classify one piece.
- **Guide**: a published editors' or practitioners' guide names it as a possible sign or
  good practice. Such a guide is a judgment, not a classifier or a causal study.
- **Editorial**: no verified study backs it as an AI signal. It is in the catalog because it
  recurs in generated copy and usually stands in for missing substance, so judge it on that
  alone.

Every numeric threshold in the catalog, and every construction not named below as measured,
is editorial and uncalibrated.

## What each pattern rests on

| Pattern | Basis |
| --- | --- |
| L1 inflated significance | Guide: Wikipedia editors list inflated claims of broad significance as possible indicators, context-dependent and not proof. The word list and counts are editorial. |
| L2 abstract scene-setting | Guide for "evolving landscape" only (same editors' guide). The other phrases are editorial. |
| L3 polished filler words | Study for excess usage of "delves", "underscores" and "showcasing" in biomedical abstracts. Treat the rest of the list as editorial. |
| L4 unattributed consensus | Editorial. |
| L5 empty assurances | Editorial. PostHog's guide argues the same case for specifics and candor about limits (practitioner guidance). |
| S1, S2, S4, S5, S6 | Editorial. |
| S3 participial tails and noun stacks | Study for differences in rates of present participial clauses and nominalizations in the tested models and genres. The catalog's patterns are editorial proxies, not the study's measures. |
| T1 one shape, T2 flat sentence length | Editorial. The study below found that tested models struggled to match stylistic variation across genres; it does not validate these measures or thresholds. |
| T3 one opening | Editorial; headline studies below are a limit on over-tuning, not support for a threshold. |
| T4, T5, T6 | Editorial. |
| N1, N3, N4, N5 | Editorial. |
| N2 synthetic first-person experience | Two separate bases. LinkedIn's stated policy says posts should represent the member's own voice and perspective (platform policy). The author-confirmation rule is an ethical rule and makes no evidence claim. |

A mixed pattern is mixed at the word or claim level: the measured part supports only what it
measured, never the rest of the entry.

## Human judgment of authorship

- In six experiments with 4,600 participants, people could not reliably detect AI-generated
  self-presentations in professional, hospitality and dating contexts.
  [PMC](https://pmc.ncbi.nlm.nih.gov/articles/PMC10089155/)
- The same study identifies first-person pronouns and contractions as flawed heuristics for
  judging human authorship. It applies to those self-presentations.
  [PMC](https://pmc.ncbi.nlm.nih.gov/articles/PMC10089155/)
- In a convenience sample, 140 instructors and 145 students picked the ChatGPT essay from a
  pair 70% and 60% of the time. Experience, subject expertise and confidence did not
  reliably predict better performance.
  [Springer](https://link.springer.com/article/10.1007/s40979-024-00158-3)

These are self-presentations and paired essays. Neither is authorship detection on one
developer's post, so neither supports a verdict on a person.

## Aggregate differences between human and model text

- A study of parallel human and LLM corpora found systematic lexical, grammatical and
  rhetorical differences, in aggregate. In the models and genres studied, LLMs struggled to
  match human stylistic variation. [PMC](https://pmc.ncbi.nlm.nih.gov/articles/PMC11874169/)
- From excess vocabulary across more than 15 million PubMed abstracts, at least 13.5% of 2024
  abstracts were estimated to be processed with LLMs. This is an inferred lower bound, not a
  count of observed authorship, and not about social media. The study reports strong excess
  2024 usage of "delves", "underscores" and "showcasing", including their inflections.
  [PMC](https://pmc.ncbi.nlm.nih.gov/articles/PMC12219543/)

Both are aggregate signals, not an individual verdict, and they say nothing about developer
writing.

## Vendor prevalence figures

A detector vendor classified 4,061 of 5,000 sampled public LinkedIn posts of 100+ words as
"Likely AI", limited to posts its own topic-and-date searches found.
[Originality.ai](https://originality.ai/blog/ai-content-published-linkedin)

Use it as a negative example. The vendor chose the sample (search terms, dates, 100+ words)
and applied its own classifier, with no verified authorship. It cannot support a
platform-wide rate, a claim about any author, or a base rate for a flag.

## Practitioner guides

- Wikipedia's editors' guide says its indicators are context-dependent, descriptive and not
  proof that text was AI-generated, and lists inflated claims of broad significance,
  including "evolving landscape", as possible indicators. It supports L1 and the "evolving
  landscape" phrase. [Wikipedia](https://en.wikipedia.org/wiki/Wikipedia:Signs_of_AI_writing)
- PostHog's voice guidance favors concrete nouns, directness and honesty about limitations
  over polish. It supports L5 and the voice choices in the voice guidance. It is one
  company's judgment, with no measured effect.
  [PostHog handbook](https://posthog.com/handbook/brand/tone)

## Headline and opening evidence

- Across 8,977 historical Upworthy headline experiments, more concreteness raised
  click-through for too-vague headlines and lowered it for too-concrete ones. It measures
  clicks, not reading or trust.
  [Nature](https://www.nature.com/articles/s41598-024-81575-9)
- Linguistic features predicted the higher-click-through Upworthy variant 54% of the time
  across all pairs. [PLOS ONE](https://journals.plos.org/plosone/article?id=10.1371/journal.pone.0281682)

Both limit over-tuning a T3 opening: adding more identifiers is not always better.

A practitioner example of a concrete opening: Dudycz's article on fixing event-sourcing bugs
opens with bad data from integrations, users and shipped changes, then walks through a
support scenario in a hotel reservations system. The article introduces that scenario as
hypothetical ("Imagine we're working on..."), so it is an illustrated scene, not a documented
incident. [event-driven.io](https://event-driven.io/en/fixing-bugs-in-event-sourcing-is-hard/)
Label an invented scene as hypothetical, as the article does. Present an opening as a real
incident only when the author can point to something inspectable; never supply a scene the
editor made up as fact.

## Responses to AI assistance

- In an experiment with 680 US participants (a preprint, not peer reviewed), some AI
  assistance increased engagement and content volume while lowering perceived quality and
  authenticity of discussion. [arXiv](https://arxiv.org/abs/2506.14295)
- A systematic review of 47 journalism studies found no consistent trust penalty from cues
  about AI involvement. Effects depended on topic, baseline trust, source cues and signaled
  human oversight. It is not about developer posts.
  [PMC](https://pmc.ncbi.nlm.nih.gov/articles/PMC13183635/)

The outcomes differ (engagement, perceived authenticity, trust) and neither measures the
reach of developer posts. Use them only as limits on generalizing.

## Platform statements

These are living sources, as are the Wikipedia and PostHog guides above: reread the current statement before citing any of them.

- LinkedIn: "It's ok to use AI to help you write, but your posts and comments need to
  represent your voice and your perspectives." It also says content that appears
  AI-generated and lacks clear perspective is less likely to be widely distributed beyond the
  author's immediate network. Both conditions must hold, and it is LinkedIn's own account,
  not independently measured reach.
  [LinkedIn](https://news.linkedin.com/2026/keeping-conversations-real-on-linkedin)
- Hacker News guidelines: the comment guidelines say "Don't post generated text or
  AI-edited text. HN is for conversation between humans." The submission guidelines
  separately say "Please don't put generated text in HN posts." Neither is a claim about
  independently measured behavior. Cratis's own stricter policy covers all HN copy, whether
  title, text or comment.
  [HN guidelines](https://news.ycombinator.com/newsguidelines.html)
