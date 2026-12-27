# Build bar

A bar with nine slots for builders. A player attaches Builders Club furni to the slots, then places a furni again and again with one click on the slot and a click for each tile.

- A player makes build profiles, gives each a name and swaps them on the bar. Each profile has its own nine furni.
- Only furni from the Builders Club warehouse go on the bar. Furni from the normal catalogue cost credits, so the bar refuses them.
- The player moves the bar to any place on the screen, makes it small, or hides it with the build bar button in the room tools.
- Each slot can have its own direction and state, and the bar can place all furni at a set height.
- The profiles stay after a logout and on other devices, because the emulator keeps them.

The idea for this plugin comes from **Rustbbo**. Thank you! See [the video](https://x.com/cebolla_one/status/2137010149198045570) that it is based on.

The build bar has two parts. You need both.

| Part | Runs in | Version | Install guide |
|---|---|---|---|
| Server part | the PlusEMU emulator | 1.0.0 | [server/README.md](server/README.md) |
| Client part | the Volt client | 1.0.1 | [client/README.md](client/README.md) |

What must match is the message version: both parts say `"messages": 1`.

## Screenshots

| The standard look, with the profiles | Liquid glass, light, with the options of a slot |
|---|---|
| ![The bar in the standard look with the list of profiles](screenshots/air.png) | ![The bar in light liquid glass with the options of a slot](screenshots/liquid-glass-light.png) |
| **Liquid glass, dark, with the furni to choose from** | **Cyberpunk, while a furni is placed at a set height** |
| ![The bar in dark liquid glass with the Builders Club furni](screenshots/liquid-glass-dark.png) | ![The bar in cyberpunk while a furni is placed](screenshots/cyberpunk.png) |
| **On a phone** | |
| ![The bar on a phone](screenshots/phone.png) | |

## Where you type things

The guides use four places. This is what each one means:

| What you see in the guide | Where you type it |
|---|---|
| A command that starts with `sudo` | **Linux server:** a terminal on the server. From your own PC, log in with SSH, for example `ssh root@203.0.113.7` (use your server's address). |
| A PowerShell command | **Windows server:** PowerShell as Administrator. Open the Start menu, type `PowerShell`, right-click "Windows PowerShell" and choose "Run as administrator". |
| A command that starts with `:`, such as `:plugins list` | **In the hotel:** log in to your hotel as a staff member, enter any room and type it in the chat bar. Other players do not see it. |
| SQL, such as `INSERT ...` | **A database tool:** HeidiSQL on your PC, or `mariadb` on the server. The [installer README](https://github.com/plus-emulator/plusemu-installer#retrieve-passwords-and-connect-to-mariadb) shows how to connect. |

A hotel made with the PlusEMU installer runs the emulator as a background service. It has no console window where you can type. To load a new plugin there, you restart the emulator service. The guides show the command.

## Install

1. Install the [server part](server/README.md#install) in the emulator.
2. Install the [client part](client/README.md#install) in the client.
3. Players load the hotel page again. In their own room, the bar shows above the chat bar.

Each guide has the steps for a Linux server and for a Windows server. Both use the folders that the PlusEMU installer makes: `/var/www/hotel` on Linux and `C:\Hotel` on Windows.

## How players use it

The bar shows for a player who may place Builders Club furni in the room: the owner of the room, or an admin of the group of the room. The rules of the Builders Club stay as they are, with the limit of furni and the rule for players without a membership.

| To do this | Do this |
|---|---|
| Attach a furni | Click an empty slot and choose a furni, or drag one from the Builders Club warehouse onto a slot. |
| Place a furni | Click its slot, then click a tile for each furni. `Esc` or a second click on the slot stops. |
| Set the direction or the state | Right-click the slot. On a phone, hold it. "Change" and "Remove" are there too. |
| Place at a set height | Click "Z" and type a height from 0 to 40, or use the arrows. |
| Make a profile | Click the plus and type a name. |
| Rename a profile | Click the pencil. |
| Swap profiles | Use the arrows, or click the name of the profile and choose one from the list. |
| Delete a profile | Click the name of the profile, then the cross behind the profile. The furni in the room stay. |
| Move the bar | Drag the dots at the left. A double-click on them puts the bar back. |
| Hide or show the bar | Click the build bar button in the room tools. In a room where you may not use the bar, a whisper says so. |

| Keys | What they do |
|---|---|
| `Alt` + `1` to `9` | Use a slot. |
| `Alt` + `Up` or `Down` | The previous or the next profile. |
| `Esc` | Close the open panel, or stop placing. |

A player can have up to 20 profiles, with names up to 25 characters. The server part has [settings](server/README.md#settings) for both.

## Themes

The bar matches the standard look of Volt, liquid glass (light and dark) and cyberpunk. It takes its colours, corners and edges from the theme. See [client/README.md](client/README.md#themes).
