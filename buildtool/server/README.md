# Build tool: server part

The part of the build tool that runs in the PlusEMU emulator. It keeps the selection and the history of each builder, and changes the furni through the rooms API of the emulator, with the rules of the player. The [client part](../client/README.md) shows the window.

Version 1.1.0.

## What you need

- PlusEMU with plugin SDK 1.1 or later. The server part moves furni with an exact height and state, which SDK 1.1 adds. An emulator with SDK 1.0 (PlusEMU v1.1.0) does not load the plugin. Its log then says `The plugin needs SDK 1.1. This emulator has SDK 1.0. Update the emulator.`
- The client part of the build tool in Volt.
- Access to the server: SSH on Linux, Remote Desktop on Windows.

Not sure where to type a command? See [Where you type things](../README.md#where-you-type-things).

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is next to `Plus Emulator.dll`. Make the folder when it is not there.

### Linux

Type these commands in a terminal on the server.

1. Download the server part and unpack it:

   ```bash
   cd /tmp
   curl -fLO https://github.com/plus-emulator/official-plugins/releases/download/buildtool-v1.1.0/buildtool-server-1.1.0.zip
   unzip -o buildtool-server-1.1.0.zip
   ```

   When the server says `unzip: command not found`, install it first with `sudo apt install unzip`.

2. Copy the plugin into the `plugins` folder of the emulator:

   ```bash
   sudo cp buildtool.dll /var/www/hotel/emulator/plugins/
   ```

3. Restart the emulator, so it loads the plugin. Players are disconnected for a few seconds:

   ```bash
   sudo systemctl restart plusemu
   ```

4. Check that the plugin runs. Watch the log of the emulator:

   ```bash
   sudo journalctl -u plusemu -f
   ```

   Wait for the line `Plugins: 1 of 1 are running` (the numbers count all your plugins). Press `Ctrl+C` to stop watching.

### Windows

Type these commands in PowerShell as Administrator on the server.

1. Download the server part and unpack it:

   ```powershell
   cd $env:TEMP
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/releases/download/buildtool-v1.1.0/buildtool-server-1.1.0.zip -OutFile buildtool-server.zip
   Expand-Archive buildtool-server.zip -DestinationPath buildtool-server -Force
   ```

2. Copy the plugin into the `plugins` folder of the emulator:

   ```powershell
   Copy-Item buildtool-server\buildtool.dll C:\Hotel\emulator\plugins\
   ```

   You can also do this in File Explorer: copy `buildtool.dll` into `C:\Hotel\emulator\plugins`.

3. Restart the emulator, so it loads the plugin. Players are disconnected for a few seconds:

   ```powershell
   Restart-Service PlusEMU
   ```

4. Check that the plugin runs. Watch the log of the emulator:

   ```powershell
   Get-Content C:\Hotel\emulator\service\shawl_for_PlusEMU_rCURRENT.log -Tail 50 -Wait
   ```

   Wait for the line `Plugins: 1 of 1 are running` (the numbers count all your plugins). Press `Ctrl+C` to stop watching.

### Check in the hotel

Log in to the hotel with the owner account, enter a room, and type in the chat:

```text
:plugins list
```

A notice shows each plugin. The line `buildtool` must show version 1.1.0 and the state `Active`.

### An emulator that you start by hand

When you start the emulator yourself in a window (not as a service), that window is the server console. There you can load the plugin without a restart: copy the DLL, then type `plugins reload` in the window, and check with `plugins list`.

### Next

Every player may use the tool right after the install. To choose the ranks yourself, see [Who may use the tool](#who-may-use-the-tool). Then install the [client part](../client/README.md#install). The server part has no tables: the selection and the history live in memory.

## Who may use the tool

Right after the install, every player may use the build tool. To let only some ranks use it:

1. Turn the setting `all_players` off (see [Settings](#settings)):

   ```sql
   UPDATE server_settings SET value = 'false' WHERE `key` = 'plugin.buildtool.all_players';
   ```

2. Give the permission key `buildtool.use` to the ranks that may build, as below.

Then only a player whose rank has the key may use the tool. Without the key, the window says that the tool is not for them, and every action does nothing.

The emulator adds the key at the start. Give it to a rank with a row in `role_permissions`, then type `:update permissions` in the hotel chat:

```sql
INSERT INTO role_permissions (role_id, permission_key) VALUES (7, 'buildtool.use');
```

Here `7` is the id of the rank in the table `roles`. To give the tool to every rank:

```sql
INSERT INTO role_permissions (role_id, permission_key) SELECT id, 'buildtool.use' FROM roles;
```

To take it away from a rank, delete its row and type `:update permissions` again:

```sql
DELETE FROM role_permissions WHERE role_id = 7 AND permission_key = 'buildtool.use';
```

## Rights

The key only says who may use the tool. The hotel decides every change with the same rules as when the player moves a furni by hand:

- **The owner of the room** changes every furni in it.
- **A player with rights in the room** changes every furni in it. The owner gives rights in the room settings.
- **Staff** change furni in any room when their rank has the permission key `room.rights.any` or `room.owner.any`.
- **A player without rights** changes nothing. The window says so, and each action tells how many furni the hotel refused.

A pick up sends each furni to the inventory of its owner, also when another player picks it up. A copy takes the furni from the inventory of the builder, so a builder copies only furni they own more of. Undo and redo run again with the rights of that moment: when the owner takes the rights away, an undo changes nothing.

An undo of a pick up places back only the furni of the builder, from the builder's inventory. The furni of other players went back to their own inventory, and stay there.

## Limits

These limits keep one builder from slowing down a room or the hotel:

- A selection has at most 200 floor furni (setting `max_furni`). One action changes at most the furni of the selection.
- The emulator changes the furni one by one, and lets the room run between two furni.
- After an action, the builder waits 10 ms for each furni it changed before the next action. A move of 200 furni so waits 2 seconds.
- The history keeps the last 20 steps of each builder. It ends, with the selection, when the builder leaves the room or logs out.

The tool works on floor furni only. The rooms API of the emulator cannot move a wall furni, so a click on a wall furni does nothing.

## Settings

The settings are in the table `server_settings` with the key `plugin.buildtool.<name>`. After a change, type `:update settings` in the hotel chat (as staff, in any room).

| Setting | Default | What it does |
|---|---|---|
| `max_furni` | 200 | The most furni in a selection, from 1 to 1000. A builder sees the number in the window. |
| `all_players` | true | `true`: every player may use the tool. `false`: only ranks with the key `buildtool.use`. |

For example, to allow 400 furni:

```sql
UPDATE server_settings SET value = '400' WHERE `key` = 'plugin.buildtool.max_furni';
```

## Texts

The server part has no texts for players. It answers the client part with a short code, and the client part shows the text in the language of the hotel.

## Update

1. Download the new `buildtool-server-<version>.zip` from the [releases](https://github.com/plus-emulator/official-plugins/releases) and unpack it, as in [Install](#install) step 1.
2. Copy the new `buildtool.dll` over the old one:
   - Linux: `sudo cp buildtool.dll /var/www/hotel/emulator/plugins/`
   - Windows: `Copy-Item buildtool-server\buildtool.dll C:\Hotel\emulator\plugins\ -Force`
3. Restart the emulator: `sudo systemctl restart plusemu` on Linux, `Restart-Service PlusEMU` on Windows. An emulator that you start by hand: type `plugins reload buildtool` in its window.
4. Check with `:plugins list` in the hotel chat that the new version is `Active`.

A restart ends the selection and the history of the builders who are online.

## Remove

1. Delete the plugin:
   - Linux: `sudo rm /var/www/hotel/emulator/plugins/buildtool.dll`
   - Windows: `Remove-Item C:\Hotel\emulator\plugins\buildtool.dll`
2. Restart the emulator, as in Update step 3.
3. Remove the client part too: see the [client README](../client/README.md#remove).

The plugin leaves nothing behind in the database except its setting rows `plugin.buildtool.max_furni` and `plugin.buildtool.all_players`, and the rows of `buildtool.use` in `role_permissions`.

## Messages between the parts

| Name | Direction | Content |
|---|---|---|
| `buildtool.selection` | to the client | The number of selected furni, the limit, whether undo and redo can run, and the ids of the selected furni. |
| `buildtool.select` | request | A furni id. It joins the selection, or leaves it when it was in it. |
| `buildtool.select_area` | request | A rectangle of tiles: `x`, `y`, `width` and `length`. The floor furni fully inside it join the selection. |
| `buildtool.grow` | request | `Area` or `SameKind`. |
| `buildtool.clear` | request | Empties the selection. |
| `buildtool.move`, `buildtool.copy` | request | A direction: `North`, `East`, `South` or `West`. |
| `buildtool.height`, `buildtool.raise` | request | A height from 0 to 40, or a step to raise (above 0) or lower (below 0). |
| `buildtool.state`, `buildtool.rotate` | request | A number state, or a direction from 0 to 7. |
| `buildtool.pick_up`, `buildtool.undo`, `buildtool.redo` | request | No data. |

Each request answers with a `BuildResult`: `ok`, the number of furni `done` and `failed`, or a code when nothing ran: `no_room`, `no_selection`, `limit`, `busy`, `bad_value`, `bad_tile` (a furni would land on a tile without floor), `nothing_to_undo`, `nothing_to_redo` or `failed`.

## Build and test from source

You need the .NET SDK 11.0.100 or a later patch. From the root of this repository:

```bash
dotnet test buildtool/server/tests
dotnet build buildtool/server/source -c Release
cp buildtool/server/source/bin/Release/net11.0/buildtool.dll buildtool/server/dist/
```

The build uses the plugin SDK and test packages in `packages/` of this repository (see `nuget.config`), so you do not need a copy of PlusEMU. The tests run the plugin in the fake hotel of `Plus.Plugin.Testing`. The DLL has `plugin.json` inside it, so you copy only the one file. The build also writes `source/messages.json`: copy it to `client/source/server-part/messages.json` when you change a message, and build the client part again.

Only `buildtool.dll` goes into the emulator. The emulator brings the plugin SDK itself.
