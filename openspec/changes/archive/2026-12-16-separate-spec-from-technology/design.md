## Context

Slotter is the only system implementing the specs. The specs may later be implemented with other architecture decisions to test them. The workflow (`docs/development/index.md`) distinguishes spec changes from changes without spec change.

## Decisions

- One spec layer, implementation-free (ISO/IEC/IEEE 29148: requirements state what, not how). Specs describe rules, texts, URLs, configuration keys, required distinctions and quality constraints such as contrast.
- Design stays out of the specs: colours, component types, placement and pixel values. Viewport widths that switch behavior (e.g. week or day view) stay, because tests and reimplementations need the threshold. The theme and components of the code are the source for them. A design change needs no spec change as long as the specs stay true.
- Technology stays out of the specs: languages, frameworks, libraries, class, table and transaction names, cookies. These belong in `design.md` of a change and in the decision log.
- URLs and configuration keys stay: they are interfaces for users, links and operators. This includes `Serilog:MinimumLevel`.
- The schedule colour stays: users choose it, so it is data.
- Where a distinction matters (own bookings, closed time, diffs), the spec requires it without naming how it is shown. Whether it may rely on colour alone (WCAG 2.2, 1.4.1) is a behavior change and follows in issue #83.
- Scenario titles keep their wording where OpenSpec cannot rename scenarios in a MODIFIED block.
- Alternatives: concrete design in the specs (rejected: every design change becomes a spec change, and a reimplementation copies one look); a second spec layer for Slotter's design (rejected: there is only one system).

## Risks / Trade-offs

- The look of Slotter is no longer reviewed through spec deltas. Mitigation: screenshots in the docs and the pull request review.
