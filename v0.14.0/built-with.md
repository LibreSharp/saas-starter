---
url: /saas-starter/v0.14.0/built-with.md
---
# Built with the template

Apps made with the template, and what they taught it. The template's rule is that features come
from real use, so each app here is also the test of the version it was built on.

## Hairy Notes

[Hairy Notes](https://www.hairynotes.com) is the first app built on the template, and the one
it is tested against. It's Trello-style boards and checklists with game mechanics: finishing a
task scores points and builds combos, with daily caps per player. It's made for busy,
fast-moving brains, and for anyone who finds a plain checklist hard to keep up with.

| | |
|---|---|
| **Site** | [www.hairynotes.com](https://www.hairynotes.com) |
| **Started on** | v0.10.0 |
| **Options** | `--Auth saas` (accounts, organisations, billing and integrations), Marten, with tests |
| **Upgraded with** | [`upgrade-patch.sh`](./upgrading/), to v0.10.1 |

It uses the template's accounts, organisations (families, teams, work and school), plans and
limits, notifications and public pages as they are, and adds its own boards, cards, checklists
and game rules on top, in its own folders, as the [guide](./guide/extending.md) describes.

### What it taught the template

Everything the template gained from Hairy Notes was needed for real, not planned. A few examples
from the release notes:

* **A new default design** in v0.10.1: the sidebar, tabs for Settings and the organisation, and
  pages that lead with what's there. The first version felt packed once a real app was in it.
* **`--DisplayName`**: the app's visible name ("Hairy Notes") separate from its C# project name
  (`HairyNotes`).
* **A CI workflow in every app**, adapted from the template's own, and a `.gitignore` fix for the
  published app's generated code.
* **Public how-to and blog pages** written in Markdown, and **a complete MCP server**, both on
  the [roadmap](https://github.com/LibreSharp/saas-starter/blob/main/ROADMAP.md) to 1.0.

Its upgrade from one template version to the next is also the evidence that
[`upgrade-patch.sh`](./upgrading/) works on an app that isn't in this repository.

## Add your app

Built something on the template? [Open an issue](https://github.com/LibreSharp/saas-starter/issues)
with its name, address and the options you chose. What it needed that the template lacked is the
most useful part.
