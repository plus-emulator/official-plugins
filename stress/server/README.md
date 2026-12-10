# Stress test: server part

The stress test runs in the PlusEMU emulator. It adds players and bots without an account to a room with the temporary avatars of the plugin SDK.

Version 1.0.0.

## What you need

- PlusEMU v1.7.0 or later (plugin SDK 1.4). SDK 1.4 lets a plugin add temporary avatars to a room. An emulator with an older SDK does not load the plugin. Its log then says `The plugin needs SDK 1.4. This emulator has SDK 1.3. Update the emulator.`
- Access to the server: SSH on Linux, Remote Desktop on Windows.

PlusEMU v1.7.0 also removes the old built-in `:stress` command. This plugin brings it back with the same words.

Not sure where to type a command? See [Where you type things](../README.md#where-you-type-things).

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is next to `Plus Emulator.dll`. Make the folder when it is not there.

### Linux

Type these commands in a terminal on the server.

1. Download the server part and unpack it:

   ```bash
   cd /tmp
   curl -fLO https://github.com/plus-emulator/official-plugins/releases/latest/download/stress-server-1.0.0.zip
   unzip -o stress-server-1.0.0.zip
   ```

   When the server says `unzip: command not found`, install it first with `sudo apt install unzip`.

2. Copy the plugin into the `plugins` folder of the emulator:

   ```bash
   sudo cp stress.dll /var/www/hotel/emulator/plugins/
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
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/releases/latest/download/stress-server-1.0.0.zip -OutFile stress-server.zip
   Expand-Archive stress-server.zip -DestinationPath stress-server -Force
   ```

2. Copy the plugin into the `plugins` folder of the emulator:

   ```powershell
   Copy-Item stress-server\stress.dll C:\Hotel\emulator\plugins\
   ```

   You can also do this in File Explorer: copy `stress.dll` into `C:\Hotel\emulator\plugins`.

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

A notice shows each plugin. The line `stress` must show version 1.0.0 and the state `Active`.

### An emulator that you start by hand

When you start the emulator yourself in a window (not as a service), that window is the server console. There you can load the plugin without a restart: copy the DLL, then type `plugins reload` in the window, and check with `plugins list`.

### Next

Give the ranks that may use `:stress` the keys below. The owner rank has them already.

## Commands

| Command | What it does |
|---|---|
| `:stress players <1-2000>` | Brings players in at the door. They walk to a new tile every few seconds and talk now and then. |
| `:stress players <1-2000> heavy` | Puts players on horses on the roller under you, or on the first roller of the room. Each horse counts as one more avatar. Heavy players do not walk. |
| `:stress players clear` | Removes the players and their horses. |
| `:stress bots <1-2000>` | Brings bots in at the door. They walk around by themselves. |
| `:stress bots clear` | Removes the bots. |

Rules:

- You use it in your own rooms. A rank with `stress.any_room` uses it in every room that has an owner. It never works in a public room.
- You wait 10 seconds between two requests that add avatars. A clear needs no wait.
- A room holds at most 2,000 stress avatars and horses, and the hotel 4,000. A request that does not fit in the room is refused. A request that reaches the hotel limit stops there and says how many came in.
- When you leave the room, all stress avatars of that room leave. They also leave when the room unloads or the plugin stops.

## Permission keys

| Key | What it allows |
|---|---|
| `stress.spawn` | Use `:stress`. |
| `stress.any_room` | Use `:stress` in rooms of other players. |

PlusEMU v1.7.0 gives these keys to every rank that had the old key `command.stress`, so the owner rank has them after the update. To give a rank a key, add it and type `:update permissions` in the hotel chat:

```sql
INSERT INTO role_permissions (role_id, permission_key) VALUES (7, 'stress.spawn');
```

Here `7` is the id of the rank in the table `roles`. The plugin has no settings and no tables.

## Update

1. Download the new `stress-server-<version>.zip` from the [releases](https://github.com/plus-emulator/official-plugins/releases) and unpack it, as in [Install](#install) step 1.
2. Copy the new `stress.dll` over the old one:
   - Linux: `sudo cp stress.dll /var/www/hotel/emulator/plugins/`
   - Windows: `Copy-Item stress-server\stress.dll C:\Hotel\emulator\plugins\ -Force`
3. Restart the emulator: `sudo systemctl restart plusemu` on Linux, `Restart-Service PlusEMU` on Windows. An emulator that you start by hand: type `plugins reload stress` in its window.
4. Check with `:plugins list` in the hotel chat that the new version is `Active`.

## Remove

1. Delete the plugin:
   - Linux: `sudo rm /var/www/hotel/emulator/plugins/stress.dll`
   - Windows: `Remove-Item C:\Hotel\emulator\plugins\stress.dll`
2. Restart the emulator, as in Update step 3.

The plugin leaves nothing behind in the database. The rows of `stress.spawn` and `stress.any_room` in `role_permissions` stay. They do nothing without the plugin.

## Build and test from source

You need the .NET SDK 11.0.100 or a later patch. From the root of this repository:

```bash
dotnet test stress/server/tests
dotnet build stress/server/source -c Release
cp stress/server/source/bin/Release/net11.0/stress.dll stress/server/dist/
```

The build uses the plugin SDK and test packages in `packages/` of this repository (see `nuget.config`), so you do not need a copy of PlusEMU. The tests run the plugin in the fake hotel of `Plus.Plugin.Testing`. The DLL has `plugin.json` inside it, so you copy only the one file.

Only `stress.dll` goes into the emulator. The emulator brings the plugin SDK itself.
