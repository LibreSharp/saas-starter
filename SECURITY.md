# Security policy

## Reporting a vulnerability

Please don't open a public issue for a security problem. Report it privately through GitHub:
**[Report a vulnerability](https://github.com/LibreSharp/saas-starter/security/advisories/new)**
(the repository's Security tab, then "Report a vulnerability").

Say what an attacker could do, which options it affects (`--Persistence`, `--Auth`), and how to
reproduce it, ideally in a freshly generated app. You'll get an answer within a week. Once it's
fixed, the fix ships in a new version, with an advisory that credits you unless you'd rather it
didn't.

A vulnerability in a package the template uses (Wolverine, Marten, ASP.NET Core, React...) belongs
with that project; tell us too if the template uses it in a way that makes it worse.

## Supported versions

The template is at 0.x: fixes go into the newest version only. Apps built on it take a fix by
upgrading (see [Upgrading](https://libresharp.github.io/saas-starter/latest/upgrading/)); the release
notes say when a version fixes a vulnerability.

## What the template does

The generated app's [security guide](docs.app/security.md) describes what it protects and what's
left to you, and maps it to the [OWASP ASVS](https://owasp.org/www-project-application-security-verification-standard/)
level 2 ([docs.app/asvs.md](docs.app/asvs.md)). CI fails when a NuGet or npm package the template
uses has a known vulnerability (`.github/workflows/vulnerabilities.yml`), checked every week too.
