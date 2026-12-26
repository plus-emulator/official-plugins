# Lamp glow: server part

The part of Lamp glow that runs in the PlusEMU emulator. It adds the lamp interactions, and tells the [client part](../client/README.md) which furni are lamps and how strong their light is.

Version 1.2.0.

## What you need

- PlusEMU v1.19.0 or later, which has plugin SDK 1.8.
- The [client part](../client/README.md) of Lamp glow in Volt.
- Access to the server: SSH on Linux, Remote Desktop on Windows.

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is next to `Plus Emulator.dll`. Make the folder when it is not there.

1. Download the server part, copy it into the `plugins` folder of the emulator, and restart the emulator. Players are disconnected for a few seconds.

   Linux, in a terminal on the server:

   ```bash
   cd /tmp
   curl -fLO https://github.com/plus-emulator/official-plugins/releases/latest/download/lampglow-server-1.2.0.zip
   unzip -o lampglow-server-1.2.0.zip
   sudo cp lampglow.dll /var/www/hotel/emulator/plugins/
   sudo systemctl restart plusemu
   ```

   Windows, in PowerShell as Administrator:

   ```powershell
   cd $env:TEMP
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/releases/latest/download/lampglow-server-1.2.0.zip -OutFile lampglow-server.zip
   Expand-Archive lampglow-server.zip -DestinationPath lampglow-server -Force
   Copy-Item lampglow-server\lampglow.dll C:\Hotel\emulator\plugins\
   Restart-Service PlusEMU
   ```

2. Type `:plugins list` in the chat of any room, as staff. The line `lampglow` must show the state `Active`.

## Choose the lamps

The column `interaction_type` in the table `furniture` makes a furni a lamp:

| Value | Use it for |
|---|---|
| `lampglow_lamp` | A furni that shows its lit picture in state 1. This is the normal case. |
| `lampglow_lamp_reversed` | A furni that shows its lit picture in state 0. |

1. Set the value. For example:

   ```sql
   UPDATE furniture SET interaction_type = 'lampglow_lamp' WHERE item_name = 'jp_lantern';
   UPDATE furniture SET interaction_type = 'lampglow_lamp_reversed' WHERE item_name = 'val15_lantern';
   ```

   The new value replaces the old interaction of the furni. Note the old value, so you can put it back.

2. Type `:update items` in the hotel chat.
3. Type `:unload` in each room that has such a lamp and is open now. Everyone leaves that room for a moment.
4. Load the hotel page again.

When the room gets light while the lamp looks off, use the other value. A furni with only one state always shines.

## Settings

The settings are in the table `server_settings` with the key `plugin.lampglow.<name>`. After a change, type `:update settings` in the hotel chat. Players see the change after they load the hotel page again.

| Setting | Default | What it does |
|---|---|---|
| `brightness` | 100 | How strong the light is, in percent: 10 to 300. |
| `reach` | 6 | How many tiles away from the lamp the light ends: 2 to 12. |
| `room_dim` | 50 | How much darker the rest of the room gets while a lamp is on, in percent: 0 to 80. The light shows only where the room is darker than normal. So with 0, only rooms with a mood light show it, and other rooms show only the halo around the lamp. |

## Remove

1. Put the old `interaction_type` back for each lamp.
2. Delete `lampglow.dll` from the `plugins` folder and restart the emulator.
3. Remove the client part too: see the [client README](../client/README.md#remove).

## Messages between the parts

| Name | Direction | Content |
|---|---|---|
| `lampglow.lamps` | request | Empty. The answer has `room` (the room of the player), `lamps` and `reversedLamps` (the furni types in that room that are lamps, by `sprite_id`), `brightness`, `reach` and `roomDim`. The camera asks it too, for the light in a photo. |

## Build and test from source

You need the .NET SDK 11.0.100 or a later patch. From the root of this repository:

```bash
dotnet test lampglow/server/tests
dotnet build lampglow/server/source -c Release
cp lampglow/server/source/bin/Release/net11.0/lampglow.dll lampglow/server/dist/
```

The build also writes `source/messages.json`. Copy it to `client/source/server-part/messages.json` when you change a message, and build the client part again.
