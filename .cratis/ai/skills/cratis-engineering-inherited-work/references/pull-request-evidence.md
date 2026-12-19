<!-- cratis-ai-managed: skills/cratis-engineering-inherited-work/references/pull-request-evidence.md -->
# Pull request evidence

Use the target repository, not the contributor's fork. In the queries below, set `owner`, `repo` and `number` from the pull request URL. Read every page; a failed query, inaccessible thread or partial result is missing evidence, not an empty result. Conversation and review state can change without a new commit. Recheck the source and base before reporting and refresh changed evidence rather than calling an older snapshot current.

## Conversation

Read the title and body from the PR metadata. Get the paginated general comments with `gh api --paginate --slurp "repos/$owner/$repo/issues/$number/comments"` and review summaries with `gh api --paginate --slurp "repos/$owner/$repo/pulls/$number/reviews"`. Use both for corrections, decisions and linked work. Neither replaces the line-level threads.

## Review threads

Fetch thread IDs and resolution state first. Each invocation paginates one connection, so replies cannot consume the thread cursor:

```sh
gh api graphql --paginate --slurp -f owner="$owner" -f repo="$repo" -F number="$number" -f query='
  query($owner: String!, $repo: String!, $number: Int!, $endCursor: String) {
    repository(owner: $owner, name: $repo) {
      pullRequest(number: $number) {
        reviewThreads(first: 100, after: $endCursor) {
          pageInfo { hasNextPage endCursor }
          nodes { id isResolved isOutdated path line }
        }
      }
    }
  }'
```

For each distinct `id`, set `thread` to that ID and fetch its entire comment connection:

```sh
gh api graphql --paginate --slurp -f thread="$thread" -f query='
  query($thread: ID!, $endCursor: String) {
    node(id: $thread) {
      ... on PullRequestReviewThread {
        id
        comments(first: 100, after: $endCursor) {
          pageInfo { hasNextPage endCursor }
          nodes { id url author { login } body }
        }
      }
    }
  }'
```

Join the pages by thread ID, not file and line, which can move or become outdated. Keep comment URLs as evidence. Done when both connections reach `hasNextPage: false` for the thread list and every thread's comments, or the report identifies what could not be read.

## Issue and release evidence

Read the platform's closing issue links, paginating as for the thread list:

```sh
gh api graphql --paginate --slurp -f owner="$owner" -f repo="$repo" -F number="$number" -f query='
  query($owner: String!, $repo: String!, $number: Int!, $endCursor: String) {
    repository(owner: $owner, name: $repo) {
      pullRequest(number: $number) {
        closingIssuesReferences(first: 100, after: $endCursor) {
          pageInfo { hasNextPage endCursor }
          nodes { url }
        }
      }
    }
  }'
```

- Also read the PR prose, conversation and pinned commit messages for issue references. Resolve shorthand in context, keeping explicit cross-repository links distinct.
- For a possible replacement already shipped, inspect the merged PR and published release notes (`gh release list -R <target-repo>`, then `gh release view <tag> -R <target-repo> --json body,url`). Cratis release notes put `(#n)` at the end of the bullet that delivers a same-repository issue. When automatic issue closure is enabled, the parser can also pick up markers elsewhere outside code; check those too. This is separate from GitHub closing links. A bounded release list, a marker or a plain mention is not proof of closure.
- Open each candidate issue by its full URL: `gh issue view <issue-url> --json url,title,body,state,stateReason,closedByPullRequestsReferences`. Use its current state and closing PRs to find competing work. Verify the behavior on the pinned base even if an issue is closed.
