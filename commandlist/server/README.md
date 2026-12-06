# Command list: server part

The part of the command list that runs in the PlusEMU emulator. When a player starts to type a command, the [client part](../client/README.md) asks it for the commands that this player may use. It answers with the name, the words and the description of each command, from the emulator.

Version 1.0.0.

## What you need

- PlusEMU with plugin SDK 1.2 or later. SDK 1.2 adds the call that lists the commands a player may use. An emulator with an older SDK does not load the plugin. Its log then says `The plugin needs SDK 1.2. This emulator has SDK 1.1. Update the emulator.`
- The client part of the command list in Volt.
- Access to the server: SSH on Linux, Remote Desktop on Windows.

Not sure where to type a command? See [Where you type things](../README.md#where-you-type-things).

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is next to `Plus Emulator.dll`. Make the folder when it is not there.

### Linux

Type these commands in a terminal on the server.

1. Download the server part and unpack it:

   ```bash
   cd /tmp
   curl -fLO https://github.com/plus-emulator/official-plugins/releases/download/commandlist-v1.0.0/commandlist-server-1.0.0.zip
   unzip -o commandlist-server-1.0.0.zip
   ```

   When the server says `unzip: command not found`, install it first with `sudo apt install unzip`.

2. Copy the plugin into the `plugins` folder of the emulator:

   ```bash
   sudo cp commandlist.dll /var/www/hotel/emulator/plugins/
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
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/releases/download/commandlist-v1.0.0/commandlist-server-1.0.0.zip -OutFile commandlist-server.zip
   Expand-Archive commandlist-server.zip -DestinationPath commandlist-server -Force
   ```

2. Copy the plugin into the `plugins` folder of the emulator:

   ```powershell
   Copy-Item commandlist-server\commandlist.dll C:\Hotel\emulator\plugins\
   ```

   You can also do this in File Explorer: copy `commandlist.dll` into `C:\Hotel\emulator\plugins`.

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

A notice shows each plugin. The line `commandlist` must show version 1.0.0 and the state `Active`.

### An emulator that you start by hand

When you start the emulator yourself in a window (not as a service), that window is the server console. There you can load the plugin without a restart: copy the DLL, then type `plugins reload` in the window, and check with `plugins list`.

### Next

Install the [client part](../client/README.md#install). The server part has no settings, no permission key and no tables.

## Who sees which command

The emulator decides, with the same rule as the chat command `:commands`:

- A command without a permission key is for every player.
- A command with a key, such as `command.ha`, is for the ranks that have that key in the table `role_permissions`.
- The commands of plugins follow the same rule. A plugin command names its own key, for example `battlepass.staff` for `:givegoldpass`.

The list comes fresh each time a player starts a command, so a change of rank shows at once. To give a rank a command, add the key and type `:update permissions` in the hotel chat:

```sql
INSERT INTO role_permissions (role_id, permission_key) VALUES (7, 'command.ha');
```

Here `7` is the id of the rank in the table `roles`.

The descriptions and the words come from the emulator and from each plugin, in the language they are written in.

## Update

1. Download the new `commandlist-server-<version>.zip` from the [releases](https://github.com/plus-emulator/official-plugins/releases) and unpack it, as in [Install](#install) step 1.
2. Copy the new `commandlist.dll` over the old one:
   - Linux: `sudo cp commandlist.dll /var/www/hotel/emulator/plugins/`
   - Windows: `Copy-Item commandlist-server\commandlist.dll C:\Hotel\emulator\plugins\ -Force`
3. Restart the emulator: `sudo systemctl restart plusemu` on Linux, `Restart-Service PlusEMU` on Windows. An emulator that you start by hand: type `plugins reload commandlist` in its window.
4. Check with `:plugins list` in the hotel chat that the new version is `Active`.

## Remove

1. Delete the plugin:
   - Linux: `sudo rm /var/www/hotel/emulator/plugins/commandlist.dll`
   - Windows: `Remove-Item C:\Hotel\emulator\plugins\commandlist.dll`
2. Restart the emulator, as in Update step 3.
3. Remove the client part too: see the [client README](../client/README.md#remove).

The plugin leaves nothing behind in the database.

## Messages between the parts

| Name | Direction | Content |
|---|---|---|
| `commandlist.commands` | request | No data. The answer has the commands that the player may use, sorted by name: `name` (without the colon), `usage` (the words, for example `%message%`, or empty) and `description`. |

## Build and test from source

You need the .NET SDK 11.0.100 or a later patch. From the root of this repository:

```bash
dotnet test commandlist/server/tests
dotnet build commandlist/server/source -c Release
cp commandlist/server/source/bin/Release/net11.0/commandlist.dll commandlist/server/dist/
```

The build uses the plugin SDK and test packages in `packages/` of this repository (see `nuget.config`), so you do not need a copy of PlusEMU. The tests run the plugin in the fake hotel of `Plus.Plugin.Testing`. The DLL has `plugin.json` inside it, so you copy only the one file. The build also writes `source/messages.json`: copy it to `client/source/server-part/messages.json` when you change a message, and build the client part again.

Only `commandlist.dll` goes into the emulator. The emulator brings the plugin SDK itself.
