# Official plugins

Plugins for hotels that run the [PlusEMU](https://github.com/plus-emulator/PlusEMU) emulator and the [Volt](https://github.com/plus-emulator/Volt) client. Each plugin comes ready to use and with its source code.

## Plugins

| Plugin | What it does | Server part | Client part |
|---|---|---|---|
| [Battle pass](battlepass/README.md) | A season with a free and a gold reward track. Players earn points by playing and claim rewards per tier. | 2.2.0 | 2.1.0 |
| [Build bar](buildbar/README.md) | Builders attach Builders Club furni to a bar with nine slots and place them with a click. They name build profiles and swap them on the bar. Idea by Rustbbo. | 1.0.0 | 1.0.0 |
| [Build tool](buildtool/README.md) | Builders select furni in a room, then move, copy, raise, turn or pick them up at once, with undo and redo. | 1.1.0 | 1.1.2 |
| [Command list](commandlist/README.md) | Shows the chat commands that a player may use above the chat bar while they type one, with the words and the description of each. | 1.0.0 | 1.0.0 |
| [Delete item](deleteitem/README.md) | Players delete furni from their own inventory, with an amount for a stack and a confirm step. | 1.0.0 | 1.0.0 |
| [Fishing](fishing/README.md) | Players fish in deep water: cast, strike at the bite and fight the fish with the mouse. A fish bucket in the avatar menu shows each fish, how many and what it sells for, in any currency. | 1.1.0 | 1.1.0 |
| [Friend categories](friendcategories/README.md) | Players sort their friends into categories of their own, and see in the console when a friend is typing to them. | 1.0.0 | 1.0.0 |
| [HabboRetros votes](habboretros/README.md) | Players vote for the hotel on HabboRetros from inside the hotel. The hotel checks each vote and pays rewards, with streak bonuses, a vote window and a toolbar icon. | 1.1.0 | 1.1.0 |
| [Lamp glow](lampglow/README.md) | Lamps light the floor, the walls, the furni and the avatars around them, in their own colour and with soft shadows. | 1.2.0 | 1.2.0 |
| [Stress test](stress/README.md) | Fills a room with up to 2,000 players and bots without an account, to see how the room and the hotel run with many avatars. | 1.0.0 | none |
| [Translator](translator/README.md) | Translates room chat and the texts of the hotel into the language of each player with Azure Translator. Players pick their language in the settings. | 1.0.0 | 1.0.0 |

## What you need

- PlusEMU v1.1.0 or later, with the plugin system.
- Volt v1.2.0 or later, with Volt Renderer v1.1.0 or later.

Some plugins need a newer version. The README of the plugin says which.

A hotel set up with the [PlusEMU installer](https://github.com/plus-emulator/plusemu-installer) 2.7.0 or later has the plugin folders already.

## How a plugin is built up

Every plugin has the same folders:

```text
<plugin>/
  README.md        what the plugin does and how to install it
  server/          the part that runs in the emulator
    README.md      install, settings and commands
    dist/          ready to use: copy this into the emulator
    source/        the source code
    tests/         the tests of the server part, when it has them
  client/          the part that runs in Volt
    README.md      install in the client
    dist/          ready to use: copy this into the client
    source/        the source code
```

A plugin with only a server part or only a client part has only that folder.

To install a plugin, you need only the `dist` folders. You can also download them as zip files from the [releases](../../releases).

## Build from source

You only need this when you change a plugin.

- Server part: the .NET SDK 11.0.100 or a later patch. The repository has the plugin SDK package in `packages/`, so you do not need a copy of PlusEMU.
- Client part: Node.js 22 or later. The plugin SDK comes from npm as `@atom-retros/volt-plugin-sdk`.

The README of each part has the exact commands.

## Licence

GPL-3.0, the same licence as PlusEMU and Volt. See [LICENSE](LICENSE).
