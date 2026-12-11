---
url: /saas-starter/v0.14.0/upgrading/versioning.md
---
# Versioning

What a version number promises, so you can tell whether taking a new version will cost you work.

The template follows [semantic versioning](https://semver.org/). An app made from it is your
code, so "taking a version" means applying its changes as a patch (see
[how to upgrade](./index.md)); the version number says how much of that patch you should expect to
resolve by hand.

## Before 1.0

Every 0.x release may break things. The big changes go into 0.x releases on purpose, each with
release notes ("Changes to know about") and an upgrade guide, so that 1.0 itself changes almost
nothing.

## From 1.0

* **Patch (1.0.1):** fixes only. Nothing an app wrote against changes. A patch to apply
  cleanly is the aim, but your own edits to the same lines can still clash.
* **Minor (1.1.0):** new features and options, with the defaults unchanged. A breaking change in a
  minor version needs an upgrade guide and, where it's possible, the old way keeps working for
  that version and is removed in the next major one.
* **Major (2.0.0):** may break anything below, with an upgrade guide.

## What counts as breaking

A change to any of these, for an app that used it as the docs describe:

* **Settings:** names, meaning and defaults of configuration keys and environment variables
  (`reference/configuration.md`), including defaults that change what happens with no
  setting at all.
* **HTTP:** endpoint paths, methods, request and response bodies, status codes and error
  `reason` values (`reference/endpoints.md`), and the claims in the access tokens.
* **Messages:** the names and fields of commands, events and notifications
  (`reference/messages.md`), because queued messages and stored events outlive a deploy.
* **The MCP endpoint:** its path, tool, resource and prompt names, their arguments and results,
  and the scopes, because assistants and the people who connected them rely on them. Adding a tool
  or an optional argument doesn't break anything; renaming or removing one, or requiring a new
  argument, does. A test in generated apps (`McpContractTests`) fails when any of them change.
* **The places the docs tell you to build in:** the folders and types the "Where to add things" page
  names as where to add things (features, roles, plans, the `Page` and `Reveal` components, the
  locale files).
* **Data:** database migrations (EF Core) and document or event shapes (Marten) that can't be
  applied to an existing database, or that need a step from you first.
* **Generating an app:** the `dotnet new` options and their meanings, `.saas-starter.json`, and
  what `upgrade-patch.sh` needs to read.

## What doesn't

* **Anything the docs don't mention,** such as the internals of a class that isn't a place to
  build in. Customised code inside it is yours; expect conflicts when the template improves it.
* **Look and wording:** the default design, the texts in `locales/en.json`, the starter home page
  and the terms and privacy pages. You are meant to replace them.
* **Packages:** updating a dependency to a new patch or minor version. A new major version of
  WolverineFx, Marten, .NET or Node.js is announced in the release notes, and gets an upgrade guide
  when it needs one.
* **Tests and docs,** other than the guides' instructions.
* **Fixes to a security problem,** which may change behaviour in a patch, and say so in the notes.

## Support

The latest minor version gets fixes. An older one gets a security fix only if the problem is
serious and the upgrade is hard, since upgrading is a patch away.
