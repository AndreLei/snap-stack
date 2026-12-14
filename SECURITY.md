# Security policy

## Reporting a vulnerability

Please **do not open a public issue** for a security problem. Report it privately instead:
on this repository's **Security** tab, choose **Report a vulnerability**. Only the maintainer sees the report.

Helpful to include: what an attacker could do, the steps to reproduce it (with demo or freely licensed files,
never your own photos), and the version or commit you tested.

You can expect a first answer within two weeks. Fixes are developed in a private security advisory and published
together with the fix.

## Supported versions

Only the latest state of `main` is supported; there are no maintained release branches yet.

## Scope

SnapStack runs locally, makes no network connections and only reads your photos. Relevant reports include, for
example: a crafted image or sidecar file that crashes the tool in a harmful way or makes it write outside the output
folder, export modifying or deleting original photos, or a vulnerable dependency that is actually reachable.
