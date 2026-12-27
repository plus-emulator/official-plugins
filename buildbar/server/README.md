# Build bar: server part

The part of the build bar that runs in the PlusEMU emulator. It keeps the build profiles of each player, and gives a furni that the player places from the bar the height and the state of the bar.

Version 1.0.0.

## What you need

- PlusEMU with plugin SDK 1.8 or later. An emulator with an older SDK does not load the plugin and says so in its log.
- The client part of the build bar in Volt.
- Access to the server: SSH on Linux, Remote Desktop on Windows.

Not sure where to type a command? See [Where you type things](../README.md#where-you-type-things).

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is next to `Plus Emulator.dll`. Make the folder when it is not there.

### Linux

Type these commands in a terminal on the server.

1. Download the server part and unpack it:

   ```bash
   cd /tmp
   curl -fLO https://github.com/plus-emulator/official-plugins/releases/latest/download/buildbar-server-1.0.0.zip
   unzip -o buildbar-server-1.0.0.zip
   ```

   When the server says `unzip: command not found`, install it first with `sudo apt install unzip`.

2. Copy the plugin into the `plugins` folder of the emulator:

   ```bash
   sudo cp buildbar.dll /var/www/hotel/emulator/plugins/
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
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/releases/latest/download/buildbar-server-1.0.0.zip -OutFile buildbar-server.zip
   Expand-Archive buildbar-server.zip -DestinationPath buildbar-server -Force
   ```

2. Copy the plugin into the `plugins` folder of the emulator:

   ```powershell
   Copy-Item buildbar-server\buildbar.dll C:\Hotel\emulator\plugins\
   ```

   You can also do this in File Explorer: copy `buildbar.dll` into `C:\Hotel\emulator\plugins`.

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

A notice shows each plugin. The line `buildbar` must show version 1.0.0 and the state `Active`.

### An emulator that you start by hand

When you start the emulator yourself in a window (not as a service), that window is the server console. There you can load the plugin without a restart: copy the DLL, then type `plugins reload` in the window, and check with `plugins list`.

### Next

Install the [client part](../client/README.md#install). The server part needs no permission key. It makes its own two tables the first time it runs.

## How it works

- The bar places a furni with the normal Builders Club messages of Habbo. The emulator looks the offer up in the Builders Club catalogue only and applies its own rules, so an offer from the normal catalogue is never placed and never costs credits.
- When the furni is in the room, this part gives it the height and the state of the bar. It does so with the rights of the player.
- It changes only the furni that the player places while they use the slot of that furni.
- Each player sees and changes only their own profiles.

## Settings

The settings are in the table `server_settings` with the key `plugin.buildbar.<name>`. After a change, type `:update settings` in the hotel chat (as staff, in any room).

| Setting | Default | What it does |
|---|---|---|
| `most_profiles` | 20 | How many build profiles a player may have, from 1 to 30. |
| `longest_name` | 25 | How many characters a profile name may have, from 1 to 50. |

## Update

1. Download the new `buildbar-server-<version>.zip` from the [releases](https://github.com/plus-emulator/official-plugins/releases) and unpack it, as in [Install](#install) step 1.
2. Copy the new `buildbar.dll` over the old one:
   - Linux: `sudo cp buildbar.dll /var/www/hotel/emulator/plugins/`
   - Windows: `Copy-Item buildbar-server\buildbar.dll C:\Hotel\emulator\plugins\ -Force`
3. Restart the emulator: `sudo systemctl restart plusemu` on Linux, `Restart-Service PlusEMU` on Windows. An emulator that you start by hand: type `plugins reload buildbar` in its window.
4. Check with `:plugins list` in the hotel chat that the new version is `Active`.

## Remove

1. Delete the plugin:
   - Linux: `sudo rm /var/www/hotel/emulator/plugins/buildbar.dll`
   - Windows: `Remove-Item C:\Hotel\emulator\plugins\buildbar.dll`
2. Restart the emulator, as in Update step 3.
3. Remove the client part too: see the [client README](../client/README.md#remove).

The profiles stay in the tables `plg_buildbar_profiles` and `plg_buildbar_slots`. When you install the plugin again, players get them back. To remove them for good, delete the two tables.

## Messages between the parts

| Name | Direction | Content |
|---|---|---|
| `buildbar.open` | request | A name for the first profile. A player without a profile gets one with this name. |
| `buildbar.add` | request | The name of a new profile. The bar then shows it. |
| `buildbar.rename` | request | A profile id and a new name. |
| `buildbar.remove` | request | A profile id. The last profile cannot go. |
| `buildbar.select` | request | The id of the profile that the bar shows. |
| `buildbar.set_slot` | request | A profile id and the furni of a slot: offer, type, wall or floor, direction and state. |
| `buildbar.clear_slot` | request | A profile id and a slot. |
| `buildbar.use` | client to server | The furni that the player places now (or 0), with its height and state. |

Each answer has all profiles, the profile that the bar shows, the two limits and an `error`: empty when it worked, else `name_empty`, `name_too_long`, `name_taken`, `too_many`, `not_found`, `last_profile` or `bad_value`.

## Build and test from source

You need the .NET SDK 11.0.100 or a later patch. From the root of this repository:

```bash
dotnet test buildbar/server/tests
dotnet build buildbar/server/source -c Release
cp buildbar/server/source/bin/Release/net11.0/buildbar.dll buildbar/server/dist/
```

The build uses the plugin SDK and test packages in `packages/` of this repository (see `nuget.config`), so you do not need a copy of PlusEMU. The tests run the plugin in the fake hotel of `Plus.Plugin.Testing`. The DLL has `plugin.json` inside it, so you copy only the one file. The build also writes `source/messages.json`: copy it to `client/source/server-part/messages.json` when you change a message, and build the client part again.

Only `buildbar.dll` goes into the emulator. The emulator brings the plugin SDK itself.
