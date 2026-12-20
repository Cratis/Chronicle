<!-- cratis-ai-managed: skills/cratis-discoverability/references/structured-data.md -->
# Structured data patterns

## Contents

- Rules
- Types per page type
- Pattern

## Rules

- One `@graph` per page with stable `@id` values. The organization `@id` is
  `https://cratis.no/#organization`, and other pages name it as `publisher`.
- Markup describes what is visible on the page, and every date is a real one.
- Add no `HowTo`. Add no new `FAQPage`; an existing one keeps its visible question and answer text.
- Use only public, owner-approved founder and company facts that are visible on the page. Founder
  `Person` nodes may be linked from the organization with stable `@id`s and public profile links;
  do not infer roles, employment or relationships from contributor accounts. Without that
  approval, reference the organization by `@id` instead of naming a person.
- Never add personal data or `Person` entities for community members, even if a profile displays
  them. Do not serialize job titles, email, location, interests or CV details into JSON-LD.
  Member profile and CV pages emit `noindex` and stay out of the sitemap. The community home and
  join pages are ordinary pages. Check the rendered robots meta tag or the `X-Robots-Tag` header;
  blocking crawling alone does not establish `noindex`.
- Shared guidance stays generic: no private or unannounced integration names, legal entity details
  or factual counts copied from source material.
- Do not add `offers`, prices, an address or contact data without owner approval.
- Validate with the schema.org validator or a rich-results test. Invalid markup is worse than none.
  Static sites hand-write `<script type="application/ld+json">`; Astro sites generate it in the
  head component, so change it there rather than per page.

## Types per page type

| Page type | Types |
| --- | --- |
| Company home | `Organization` (name, url, logo, `sameAs`) and `WebSite`; an `ItemList` of `SoftwareApplication` entries for the public products |
| Company product page | `WebPage` with a `SoftwareApplication` mirroring the home-page entry |
| Company service page | `WebPage` whose main entity is a `Service` provided by the organization; `Offer`s only with owner approval |
| Company about page | `AboutPage` with `Organization`, plus `BreadcrumbList` |
| Company essay | `BlogPosting` with headline, dates, author and publisher |
| Docs home (generated) | `Organization` and `WebSite` |
| Docs product landing (generated) | `SoftwareApplication` with `applicationCategory` `DeveloperApplication` |
| Docs hub, splash page or page with published children (generated) | `CollectionPage` |
| Docs glossary (generated) | `DefinedTermSet` with one `DefinedTerm` per table row |
| Other docs pages (generated) | `TechArticle` with `headline`, `description`, `url` and `dateModified` |
| Every docs page but home (generated) | `BreadcrumbList` |
| Blog post (generated) | `BlogPosting` with the organization as `publisher`; `dateModified` falls back to `datePublished` and `image` to the shared social image |
| Blog listing pages (generated) | `CollectionPage` with the organization; the blog index also gets the blog's `WebSite` |
| Legal pages | `WebPage` |
| Member profiles and CV pages | no `Person` or personal structured data; `noindex` |
| 404 and app hosts | none |

## Pattern

A hand-written graph for a static page; the values are illustrative, so take the title,
description and dates from the page itself.

```json
{
  "@context": "https://schema.org",
  "@graph": [
    {
      "@type": "TechArticle",
      "@id": "https://www.example.com/guides/first-view/#article",
      "headline": "Build a first view",
      "description": "Build a first view from recorded events and query it from the browser.",
      "dateModified": "YYYY-MM-DD",
      "publisher": { "@id": "https://cratis.no/#organization" },
      "mainEntityOfPage": "https://www.example.com/guides/first-view/"
    },
    {
      "@type": "BreadcrumbList",
      "itemListElement": [
        { "@type": "ListItem", "position": 1, "name": "Guides", "item": "https://www.example.com/guides/" },
        { "@type": "ListItem", "position": 2, "name": "Build a first view" }
      ]
    }
  ]
}
```
