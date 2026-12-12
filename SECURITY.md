# Security policy

Mascoro handles personal data. We take every report seriously.

## Reporting a vulnerability

**Please do not open a public issue.** Use GitHub's private reporting instead:
repository → **Security** → **Report a vulnerability**.

Include what you did, what happened, and — if possible — a minimal example with **invented** data. You will get an answer within
14 days. Once a fix is released, we credit you in the changelog unless you prefer otherwise.

## Scope

In scope: anything that could leak real data to the AI or to other people, bypass roles, tamper with the vault, audit log or
settings unnoticed, or crash Mascoro with a crafted file.

Known limits are documented honestly in [docs/security-concept.md](docs/security-concept.md) and the phase reports in
`docs/phase-reports/` (for example: no multi-factor sign-in, file parsers run in the same process).

## Supported versions

Only the latest release receives security fixes.
