# Build tool

A build tool for the rooms of your hotel. A builder picks furni in a room, then changes all of them at once:

- **Select:** click furni in the room, or hold Shift and drag over the floor to select every floor furni in that area. Selected furni glow green, as in Wired. "Area" adds every floor furni between the selected ones, "Same kind" adds every furni of the same kind in the room.
- **Move and copy:** arrow buttons move the selection one tile, or place a copy next to it. Each furni keeps its exact height, so a stacked build stays whole. A copy comes from the builder's own inventory.
- **Height, state and direction:** set an exact height, raise or lower in steps, set a state such as on or off, or turn the furni.
- **Pick up**, and **undo** and **redo** of the last 20 steps.

Every player may use the tool. The owner of the hotel can limit it to some ranks with the setting `all_players` and the permission key `buildtool.use`. The hotel decides every change with its own rules. A builder changes only furni in a room where the hotel gives them rights: their own room, a room where the owner gave them rights, or any room for staff with the right permission. Undo and redo use the rights of that moment. The tool never makes furni: a copy and an undo of a pick up take furni from the builder's inventory.

The build tool has two parts. You need both.

| Part | Runs in | Version | Install guide |
|---|---|---|---|
| Server part | the PlusEMU emulator | 1.1.0 | [server/README.md](server/README.md) |
| Client part | the Volt client | 1.1.1 | [client/README.md](client/README.md) |

What must match is the message version: both parts say `"messages": 2`. A server part 1.0.0 does not work with a client part 1.1.0, so update both.

## Screenshots

The build tool in the standard look of Volt and in the themes. Six modules of the same kind are selected and glow green in the room.

| Standard | Liquid glass light |
|---|---|
| ![Standard](screenshots/standard.png) | ![Liquid glass light](screenshots/glass-light.png) |
| **Liquid glass dark** | **Cyberpunk** |
| ![Liquid glass dark](screenshots/glass-dark.png) | ![Cyberpunk](screenshots/cyberpunk.png) |

## Where you type things

The guides use four places. This is what each one means:

| What you see in the guide | Where you type it |
|---|---|
| A command that starts with `sudo` | **Linux server:** a terminal on the server. From your own PC, log in with SSH, for example `ssh root@203.0.113.7` (use your server's address). |
| A PowerShell command | **Windows server:** PowerShell as Administrator. Open the Start menu, type `PowerShell`, right-click "Windows PowerShell" and choose "Run as administrator". |
| A command that starts with `:`, such as `:update settings` | **In the hotel:** log in to your hotel as a staff member, enter any room and type it in the chat bar. Other players do not see it. |
| SQL, such as `UPDATE ...` | **A database tool:** HeidiSQL on your PC, or `mariadb` on the server. The [installer README](https://github.com/plus-emulator/plusemu-installer#retrieve-passwords-and-connect-to-mariadb) shows how to connect. |

A hotel made with the PlusEMU installer runs the emulator as a background service. It has no console window where you can type. To load a new plugin there, you restart the emulator service. The guides show the command.

## Install

1. Install the [server part](server/README.md#install) in the emulator.
2. Install the [client part](client/README.md#install) in the client.
3. Players load the hotel page again. In a room, they open the room tools (the arrow on the left side of the room) and click "Build tool".

Each guide has the steps for a Linux server and for a Windows server. Both use the folders that the PlusEMU installer makes: `/var/www/hotel` on Linux and `C:\Hotel` on Windows.

## How builders use it

1. Open the build tool from the room tools.
2. Click furni in the room. Each click adds a furni to the selection, and a second click takes it out. Selected furni glow green while the window is open, and the window shows how many there are.
3. To select a lot at once: hold Shift and drag over the floor, then let go. Every floor furni that stands fully inside the area joins the selection. Or click two furni in opposite corners and press "Area", or click one furni and press "Same kind".
4. Press an arrow to move the selection, or an arrow under "Copy" to place a copy next to it. The copy is then the selection, so the next press adds one more copy. When one furni would land on a tile without floor, nothing moves and nothing is copied.
5. Type a value and press "Set" for the height, the state or the direction. The arrows next to "Step" raise or lower the selection by the step.
6. "Undo" and "Redo" go back and forward through the last 20 steps.

North on the arrows is up and to the right in the room, as the room is drawn.

## Themes

The window uses the buttons, fields and check box of Volt, so it looks right in the standard look of Volt and in the themes Liquid glass (light and dark) and Cyberpunk without a theme file. A theme can change the lines and spacing with the `--buildtool-*` values that [client/README.md](client/README.md#themes) lists.
