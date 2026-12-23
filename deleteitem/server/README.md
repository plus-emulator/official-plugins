# Delete item: server part

The part of Delete item that runs in the PlusEMU emulator. When a player confirms a delete in the [client part](../client/README.md), it asks the emulator to delete the chosen furni from the player's inventory.

Version 1.0.0.

## What you need

- PlusEMU with plugin SDK 1.8 or later. SDK 1.8 lets a plugin delete furni from the inventory of a player. An emulator with an older SDK does not load the plugin. Its log then says `The plugin needs SDK 1.8. This emulator has SDK 1.6. Update the emulator.`
- The client part of Delete item in Volt.
- Access to the server: SSH on Linux, Remote Desktop on Windows.

Not sure where to type a command? See [Where you type things](../README.md#where-you-type-things).

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is next to `Plus Emulator.dll`. Make the folder when it is not there.

### Linux

Type these commands in a terminal on the server.

1. Download the server part and unpack it:

   ```bash
   cd /tmp
   curl -fLO https://github.com/plus-emulator/official-plugins/releases/latest/download/deleteitem-server-1.0.0.zip
   unzip -o deleteitem-server-1.0.0.zip
   ```

   When the server says `unzip: command not found`, install it first with `sudo apt install unzip`.

2. Copy the plugin into the `plugins` folder of the emulator:

   ```bash
   sudo cp deleteitem.dll /var/www/hotel/emulator/plugins/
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
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/releases/latest/download/deleteitem-server-1.0.0.zip -OutFile deleteitem-server.zip
   Expand-Archive deleteitem-server.zip -DestinationPath deleteitem-server -Force
   ```

2. Copy the plugin into the `plugins` folder of the emulator:

   ```powershell
   Copy-Item deleteitem-server\deleteitem.dll C:\Hotel\emulator\plugins\
   ```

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

A notice shows each plugin. The line `deleteitem` must show version 1.0.0 and the state `Active`.

### Next

Install the [client part](../client/README.md#install). The server part has no settings and no tables of its own.

## Who can delete

A player needs the permission key `command.emptyitems`, the key of the chat command `:emptyitems`. A rank without the key does not see the button, and the emulator refuses its deletes. So a hotel that took `:emptyitems` away from its players keeps deleting closed. Give or take the key in the table `role_permissions`, then type `:update permissions` in the hotel chat. The button follows when the player loads the hotel page again.

## What the emulator deletes

The emulator checks each delete again. It deletes the furni only when all of these are true:

- Each furni is in the inventory of the player who asks, so not in a room and not in the inventory of someone else.
- The player does not trade at that moment.
- The delete names 1 to 500 different furni.
- No furni is a Wired chest that still has furni inside. The player empties the chest first.

When one furni fails a check, the emulator deletes none of them. The emulator writes each delete to its log, for example `deleteitem deleted 3 furni (501, 502, 503) from the inventory of player 12`.

A deleted chest of coins gives its coins back to the player, as the chat command `:emptyitems` does.

## Update

1. Download the new `deleteitem-server-<version>.zip` from the [releases](https://github.com/plus-emulator/official-plugins/releases) and unpack it, as in [Install](#install) step 1.
2. Copy the new `deleteitem.dll` over the old one:
   - Linux: `sudo cp deleteitem.dll /var/www/hotel/emulator/plugins/`
   - Windows: `Copy-Item deleteitem-server\deleteitem.dll C:\Hotel\emulator\plugins\ -Force`
3. Restart the emulator: `sudo systemctl restart plusemu` on Linux, `Restart-Service PlusEMU` on Windows. An emulator that you start by hand: type `plugins reload deleteitem` in its window.
4. Check with `:plugins list` in the hotel chat that the new version is `Active`.

## Remove

1. Delete the plugin:
   - Linux: `sudo rm /var/www/hotel/emulator/plugins/deleteitem.dll`
   - Windows: `Remove-Item C:\Hotel\emulator\plugins\deleteitem.dll`
2. Restart the emulator, as in Update step 3.
3. Remove the client part too: see the [client README](../client/README.md#remove).

The plugin leaves nothing behind in the database.

## Messages between the parts

| Name | Direction | Content |
|---|---|---|
| `deleteitem.access` | server to client | `allowed`: whether the player may delete furni. The server part sends it when the client part is ready. |
| `deleteitem.delete` | request | `furni`: the ids of the furni to delete, 1 to 500. The answer has `ok`, `error` (`not_allowed`, `invalid` or `refused` when `ok` is false) and `deleted` (how many). |

## Build and test from source

You need the .NET SDK 11.0.100 or a later patch. From the root of this repository:

```bash
dotnet test deleteitem/server/tests
dotnet build deleteitem/server/source -c Release
cp deleteitem/server/source/bin/Release/net11.0/deleteitem.dll deleteitem/server/dist/
```

The build uses the plugin SDK and test packages in `packages/` of this repository (see `nuget.config`), so you do not need a copy of PlusEMU. The tests run the plugin in the fake hotel of `Plus.Plugin.Testing`. The build also writes `source/messages.json`: copy it to `client/source/server-part/messages.json` when you change a message, and build the client part again.

Only `deleteitem.dll` goes into the emulator. The emulator brings the plugin SDK itself.
