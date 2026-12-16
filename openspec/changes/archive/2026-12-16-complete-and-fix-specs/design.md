## Context

`separate-spec-from-technology` in the same pull request rewords requirements that named design or technology. This change fixes the remaining findings of the spec review. Each requirement is modified by only one of the two changes.

## Decisions

- New specs describe the current behavior of Slotter, read from the code. Defaults of the sign-in framework (password rules, 14-day remember-me, 5 failed codes lock for 5 minutes) are written out, so they do not depend on the framework.
- Where specs contradicted each other, the code decided which statement is right.
- An email belongs to at most one account, for all login methods. Accounts are linked by user name (LDAP) or subject (OIDC), never by email, so a changed directory or provider email never breaks the link. A colliding email from a directory or provider is not taken over; registration with a used email does not reveal that the address exists. Today LDAP sign-in and registration do not enforce this (issue #91).
- Archive `separate-spec-from-technology` first; both changes touch different requirements, so the order only matters for the docs links.

## Risks / Trade-offs

- Deleting the own account as last administrator is rejected by the rules, but the personal data page shows an error page instead of a message. This is a code bug (issue #89); the spec keeps the intended behavior.
