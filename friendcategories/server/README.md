# Friend categories: server part

The part of friend categories that runs in the PlusEMU emulator. It keeps the categories of each player, puts them in the friend list that the emulator sends, and passes on who is typing to whom.

Version 1.0.0.

## What you need

- PlusEMU with plugin SDK 1.7 or later. SDK 1.7 lets a plugin check a friendship and show friend categories in the friend list. An emulator with an older SDK does not load the plugin. Its log then says `The plugin needs SDK 1.7. This emulator has SDK 1.6. Update the emulator.`
- The client part of friend categories in Volt.
- Access to the server: SSH on Linux, Remote Desktop on Windows.

Not sure where to type a command? See [Where you type things](../README.md#where-you-type-things).

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is next to `Plus Emulator.dll`. Make the folder when it is not there.

### Linux

Type these commands in a terminal on the server.

1. Download the server part and unpack it:

   ```bash
   cd /tmp
   curl -fLO https://github.com/plus-emulator/official-plugins/releases/latest/download/friendcategories-server-1.0.0.zip
   unzip -o friendcategories-server-1.0.0.zip
   ```

   When the server says `unzip: command not found`, install it first with `sudo apt install unzip`.

2. Copy the plugin into the `plugins` folder of the emulator:

   ```bash
   sudo cp friendcategories.dll /var/www/hotel/emulator/plugins/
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
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/releases/latest/download/friendcategories-server-1.0.0.zip -OutFile friendcategories-server.zip
   Expand-Archive friendcategories-server.zip -DestinationPath friendcategories-server -Force
   ```

2. Copy the plugin into the `plugins` folder of the emulator:

   ```powershell
   Copy-Item friendcategories-server\friendcategories.dll C:\Hotel\emulator\plugins\
   ```

   You can also do this in File Explorer: copy `friendcategories.dll` into `C:\Hotel\emulator\plugins`.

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

A notice shows each plugin. The line `friendcategories` must show version 1.0.0 and the state `Active`.

### An emulator that you start by hand

When you start the emulator yourself in a window (not as a service), that window is the server console. There you can load the plugin without a restart: copy the DLL, then type `plugins reload` in the window, and check with `plugins list`.

### Next

Install the [client part](../client/README.md#install). The server part needs no permission key. It makes its own two tables the first time it runs.

## How it works

- The categories go in the friend list messages of Habbo: `MessengerInit` lists the categories, and each friend has the id of its category. The emulator sends them again with every change of the friend list.
- The plugin sends the categories only after the client part tells that it is ready, at each login. A client without the client part, such as the AIR client, never gets them and keeps its normal friend list.
- A player can put only a friend in a category. When a friendship ends, the friend no longer shows in the category.
- Typing goes only to a friend who is online and has the client part.

## Settings

The settings are in the table `server_settings` with the key `plugin.friendcategories.<name>`. After a change, type `:update settings` in the hotel chat (as staff, in any room).

| Setting | Default | What it does |
|---|---|---|
| `most_categories` | 20 | How many categories a player may have, from 1 to 100. |
| `longest_name` | 25 | How many characters a category name may have, from 1 to 50. |

A player can put at most 1,000 friends in categories. Friends without a category have no limit.

## Update

1. Download the new `friendcategories-server-<version>.zip` from the [releases](https://github.com/plus-emulator/official-plugins/releases) and unpack it, as in [Install](#install) step 1.
2. Copy the new `friendcategories.dll` over the old one:
   - Linux: `sudo cp friendcategories.dll /var/www/hotel/emulator/plugins/`
   - Windows: `Copy-Item friendcategories-server\friendcategories.dll C:\Hotel\emulator\plugins\ -Force`
3. Restart the emulator: `sudo systemctl restart plusemu` on Linux, `Restart-Service PlusEMU` on Windows. An emulator that you start by hand: type `plugins reload friendcategories` in its window.
4. Check with `:plugins list` in the hotel chat that the new version is `Active`.

## Remove

1. Delete the plugin:
   - Linux: `sudo rm /var/www/hotel/emulator/plugins/friendcategories.dll`
   - Windows: `Remove-Item C:\Hotel\emulator\plugins\friendcategories.dll`
2. Restart the emulator, as in Update step 3.
3. Remove the client part too: see the [client README](../client/README.md#remove).

The categories stay in the tables `plg_friendcategories_categories` and `plg_friendcategories_friends`. When you install the plugin again, players get them back. To remove them for good, delete the two tables.

## Messages between the parts

| Name | Direction | Content |
|---|---|---|
| `friendcategories.list` | request | The friend (or 0). The answer has the categories, the category of that friend, and the two limits. |
| `friendcategories.add` | request | A name, and a friend (or 0) to put in the new category. |
| `friendcategories.rename` | request | A category id, a new name and the friend (or 0). |
| `friendcategories.remove` | request | A category id and the friend (or 0). Its friends go back to no category. |
| `friendcategories.move` | request | A friend and a category id. 0 means no category. |
| `friendcategories.type` | client to server | A friend and whether the player types to them. |
| `friendcategories.typing` | server to client | A friend, their name and whether they type. |

Each answer has the categories, the category of the friend in the request and an `error`: empty when it worked, else `name_empty`, `name_too_long`, `name_taken`, `too_many`, `too_many_friends`, `not_found` or `not_friend`.

## Build and test from source

You need the .NET SDK 11.0.100 or a later patch. From the root of this repository:

```bash
dotnet test friendcategories/server/tests
dotnet build friendcategories/server/source -c Release
cp friendcategories/server/source/bin/Release/net11.0/friendcategories.dll friendcategories/server/dist/
```

The build uses the plugin SDK and test packages in `packages/` of this repository (see `nuget.config`), so you do not need a copy of PlusEMU. The tests run the plugin in the fake hotel of `Plus.Plugin.Testing`. The DLL has `plugin.json` inside it, so you copy only the one file. The build also writes `source/messages.json`: copy it to `client/source/server-part/messages.json` when you change a message, and build the client part again.

Only `friendcategories.dll` goes into the emulator. The emulator brings the plugin SDK itself.
