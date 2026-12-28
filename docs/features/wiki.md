# Wiki

The wiki holds instructions, safety rules and other information as pages, for example how to operate the laser cutter. Everyone with access to a page can read it under **Wiki**; creating and changing pages needs the permission "Manage wiki".

![A wiki page with the page menu](../images/screenshots/wiki-page.png)

## Read pages

**Wiki** shows a card for each top-level page, with the beginning of its text and the pages below it. The search finds pages by title and text. A page shows its path of parent pages and when it was last changed; a menu beside it lists all pages as a tree.

![The wiki start page with a card per section](../images/screenshots/wiki-sections.png)

Each page decides who may read it: the public including visitors who are not signed in, all signed-in users, or selected roles. A page below another page is readable only for those who may read the page above it, too. The navigation shows **Wiki** once there is a page the user may read.

## Write pages

1. Choose **New page**, or **Edit** on a page.
2. Enter the title and the content. The editor offers headings, bold, italic, lists, quotes, tables and links. Link to another page with its address, e.g. `/wiki/laser-cutter`.
3. Choose the parent page, who may read the page, and the resources it belongs to.
4. Save.

The address of a page is taken from its title when it is created and stays the same when the title changes. It can be changed in the form; links to the old address then no longer work. Each change of title or content is kept as a version. **History** lists the versions with author and time; an older version can be restored, which saves it as the newest version. A page with pages below it cannot be deleted. Changes are recorded in the [event log](event-log.md), and the wiki can be included in [backups](backups.md).

## Pages on the booking page

Pages linked to a resource appear as instructions on the booking page when the resource is selected, and open in a new tab.

## Export and print

- **Download as Markdown** saves one page as a Markdown file.
- **Export wiki** saves all pages you may read as a ZIP file of Markdown files with an index; links between the pages point to the files.
- **Print** prints a page without navigation and buttons; the browser can save it as PDF.

## Rules

[Wiki spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-wiki/specs/wiki/spec.md), [wiki UI spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-wiki/specs/wiki-ui/spec.md).
