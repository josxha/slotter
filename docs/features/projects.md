# Projects

Users document what they built with the machines as project pages, for example a laser-cut box: a description with steps and a bill of materials. Other users can rebuild a project and base their own page on it. Every signed-in user can read projects; creating a project needs the permission "Create projects".

![A project page with bill of materials and members](../images/screenshots/project-page.png)

## Find projects

**Projects** shows the projects as cards with title, members and the time of the last change, newest change first. The search finds projects by title and text. Signed-in users can show the projects of one member, or with **Only my projects** their own. A rebuild names the project it is based on.

![The project list](../images/screenshots/project-list.png)

Each project decides who may read it: the public including visitors who are not signed in, or all signed-in users.

## Write a project

1. Choose **New project**.
2. Enter the title and the description. The description starts with a template in your language (overview, machines and tools, numbered steps, tips) that you can fill in, change or replace. The editor offers headings for your own sections, bold, italic, lists, quotes, tables and links.
3. Add the items of the bill of materials: name, description, count and web link, for example to a shop.
4. Add members if others worked on the project with you.
5. Choose who may read the project and save.

The project page shows its members at the top. The creator becomes the first member. Members add and remove members in the project form, also themselves to leave the project; all members have the same rights: edit, change members, restore versions and delete the project. When the last member leaves or the account is deleted, the project stays without members; the history then no longer shows author names, and only users with "Moderate projects" can change it.

Each change of title, description or bill of materials is kept as a version. **History** lists the versions with author and time; an older version can be restored, which saves it as the newest version. Changes are recorded in the [event log](event-log.md), and projects can be included in [backups](backups.md).

## Rebuild a project

**Rebuild** on a project page opens the form with the title, description and bill of materials of that project. Saving creates your own project, with you as its only member, that names the original at the top. The original lists its rebuilds at the bottom. Deleting the original keeps its rebuilds.

## Rules

[Projects spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-projects/specs/projects/spec.md), [projects UI spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-projects/specs/projects-ui/spec.md).
