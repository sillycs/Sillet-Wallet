# Sillet add-ons

Add-ons are small `.sillet` files that the community can share. Put one in the add-ons folder and press Reload on the Add-ons page (bottom of the sidebar), then switch it on.

The folder is `%AppData%\Sillet\addons`. The Add-ons page has a button that opens it.

## What an add-on can do today

- Add one shortcut to the sidebar that opens a web page in your browser
- Add pages to the sidebar built from widgets that ship inside Sillet (today: `activity-recap`, a summary of your sends, receives, swaps, busiest days, coins, networks and fees)
- Show a few extra links on its own card

You can install a `.sillet` file with Add from file on the Add-ons page, or drop it in the folder and press Reload. Remove deletes the file. The Add-ons page also offers the Activity recap with one click.

Add-ons are plain JSON text. They have no code, so they cannot read your keys, balances or sends, and they cannot change what Sillet signs.

## Format

```json
{
  "id": "hello-sillet",
  "name": "Hello Sillet",
  "version": "1.0.0",
  "author": "you",
  "description": "A shortcut to your favorite site in the sidebar",
  "shortcut": { "title": "My site", "glyph": "\uE774", "url": "https://example.com" },
  "pages": [ { "title": "My recap", "glyph": "\uE9D9", "widget": "activity-recap" } ],
  "links": [ { "title": "Docs", "url": "https://example.com/docs" } ]
}
```

| Field | Rules |
| --- | --- |
| `id` | Required. Lowercase letters, digits, dot, dash or underscore, up to 48 characters |
| `name` | Required. Up to 40 characters |
| `version`, `author`, `description` | Optional text |
| `shortcut` | Optional. `url` must be https. `glyph` is one icon character from the Segoe icon font |
| `pages` | Optional. Up to 3 entries. `widget` must be one Sillet knows (`activity-recap`), `title` up to 24 characters, `glyph` one icon character. Unknown widgets are ignored |
| `links` | Optional. Up to 8 entries, every `url` must be https |

Files over 64 KB, files with a bad `id` and links that are not https are ignored. Sillet loads at most 32 add-ons.

## Code add-ons

Add-ons that run code (a `.dll`) are not supported on purpose. Code running inside the wallet process could read keys from memory. If code add-ons come, they will run in a separate process with a small, permissioned API.
