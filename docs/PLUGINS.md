# Sillet plugins

Plugins extend Sillet. There are two kinds, and both are managed from the Plugins page at the bottom of the sidebar.

| | Simple plugin | Program plugin |
| --- | --- | --- |
| Files | one `.sillet` text file | a folder (or a `.zip`) with `plugin.sillet` and your code |
| Runs code | no | yes, in any language |
| Can add | a sidebar shortcut, links, built-in pages | pages you draw yourself, any logic you want |

Install with Add from file (a `.sillet` or a `.zip`), or put it in the plugins folder `%AppData%\Sillet\addons` and press Reload. Switch it on to use it. Remove deletes it.

## Simple plugins

```json
{
  "id": "hello-sillet",
  "name": "Hello Sillet",
  "version": "1.0.0",
  "author": "you",
  "description": "A shortcut to your favorite site in the sidebar",
  "shortcut": { "title": "My site", "glyph": "", "url": "https://example.com" },
  "pages": [ { "title": "My recap", "glyph": "", "widget": "activity-recap" } ],
  "links": [ { "title": "Docs", "url": "https://example.com/docs" } ]
}
```

| Field | Rules |
| --- | --- |
| `id` | Required. Lowercase letters, digits, dot, dash or underscore, up to 48 characters |
| `name` | Required. Up to 40 characters |
| `version`, `author`, `description` | Optional text |
| `shortcut` | Optional. `url` must be https. `glyph` is one icon character from the Segoe icon font |
| `pages` | Optional, up to 3. `widget` is `activity-recap` (built in) or `program` (see below) |
| `links` | Optional, up to 8, every `url` must be https |
| `program`, `permissions` | Only in a folder plugin, see below |

Files over 64 KB, bad ids and links that are not https are ignored. Sillet loads at most 32 plugins.

## Program plugins

A program plugin is a folder with `plugin.sillet` next to your code. Sillet starts your program when the wallet unlocks and talks to it over standard input and output, one JSON message per line. Write it in Python, Node, C#, Go, Rust, anything that can read and print lines.

```json
{
  "id": "recap-python",
  "name": "Recap in Python",
  "version": "1.0.0",
  "program": { "command": "python", "args": ["main.py"] },
  "permissions": ["activity", "notify"],
  "pages": [ { "id": "main", "title": "Python recap", "glyph": "", "widget": "program" } ]
}
```

`command` is either a plain program name (`python`, `node`, `dotnet`) or a path inside the plugin folder. `args` has up to 16 entries. A full example is in `docs/plugins/recap-python`.

### What happens when you switch it on

Sillet shows the exact command and the permissions it asked for, and you have to approve it. The approval is tied to a fingerprint of every file in the folder, so if the files change Sillet asks again. The program is stopped when you lock Sillet and started again when you unlock.

### Security model

- Sillet never gives a plugin your keys or recovery phrase, and there is no call that signs or sends anything.
- A plugin only gets the data it asked for in `permissions`, and only after you approved it.
- A program still runs with your Windows user rights, like any program you download. It is not sandboxed by Sillet. Only approve plugins from people you trust, and read the code when you can.

### Permissions

| Permission | Gives |
| --- | --- |
| `activity` | `activity.list`: your transfers (no addresses) |
| `balances` | `balances.list`: your coins and amounts |
| `notify` | `toast` messages inside Sillet |
| `links` | `open.url`: open an https link in the browser |

### Messages from Sillet to your program

```json
{"type":"start","api":1,"version":"2.2.1","permissions":["activity"]}
{"type":"open","page":"main"}
{"type":"click","page":"main","id":"refresh"}
{"type":"response","id":1,"result":[]}
{"type":"stop"}
```

### Messages from your program to Sillet

Flush after every line. Lines longer than 512 KB are dropped, and more than 60 messages per second are ignored.

```json
{"type":"render","page":"main","blocks":[]}
{"type":"toast","text":"Done"}
{"type":"request","id":1,"method":"activity.list","params":{"limit":200}}
```

Requests are answered with `{"type":"response","id":1,"result":...}` or `{"type":"response","id":1,"error":"..."}`.

| Method | Needs | Returns |
| --- | --- | --- |
| `wallet.info` | nothing | `api`, `version`, `currency`, `hideBalances`, `unlocked` |
| `activity.list` | `activity` | up to 500 transfers: `time`, `networkId`, `network`, `symbol`, `amount`, `fee`, `feeSymbol`, `incoming`, `swap` |
| `balances.list` | `balances` | `symbol`, `network`, `networkId`, `amount`, `fiat`, `loaded` |
| `open.url` | `links` | `true` |

### Drawing a page

Send `render` with a list of blocks. The page is replaced each time.

| Block | Fields |
| --- | --- |
| `heading` | `text` |
| `text` | `text`, optional `muted` |
| `divider` | none |
| `stats` | `items`: `[{label, value}]` |
| `bars` | optional `title`, `items`: `[{label, value, text, detail}]` |
| `table` | `columns`: `[text]`, `rows`: `[[text]]`, up to 8 columns and 500 rows |
| `buttons` | `items`: `[{id, label}]`, a click sends you `{"type":"click","id":...}` |

## Install as a zip

Zip the folder so that `plugin.sillet` is at the top or inside one folder. Sillet refuses zips over 30 MB, over 60 MB once unpacked or with more than 400 files, and any file that tries to escape the folder.
