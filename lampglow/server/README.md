# Lamp glow: server part

The part of Lamp glow that runs in the PlusEMU emulator. It adds the lamp interactions, and tells the [client part](../client/README.md) which furni are lamps and how strong their light is.

Version 1.0.0.

## What you need

- PlusEMU with plugin SDK 1.8 or later.
- The [client part](../client/README.md) of Lamp glow in Volt.

## Install

1. Copy `dist/lampglow.dll` into the `plugins` folder of the emulator:
   - Linux: `sudo cp lampglow.dll /var/www/hotel/emulator/plugins/`
   - Windows: `Copy-Item lampglow.dll C:\Hotel\emulator\plugins\`
2. Restart the emulator. Players are disconnected for a few seconds:
   - Linux: `sudo systemctl restart plusemu`
   - Windows: `Restart-Service PlusEMU`
3. Type `:plugins list` in the chat of any room, as staff. The line `lampglow` must show the state `Active`.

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
| `room_dim` | 50 | How much darker the rest of the room gets while a lamp is on, in percent: 0 to 80. |

## Remove

1. Put the old `interaction_type` back for each lamp.
2. Delete `lampglow.dll` from the `plugins` folder and restart the emulator.
3. Remove the client part too: see the [client README](../client/README.md#remove).

## Messages between the parts

| Name | Direction | Content |
|---|---|---|
| `lampglow.lamps` | request | Empty. The answer has `lamps` and `reversedLamps` (the ids of the lamps in the room of the player), `brightness`, `reach` and `roomDim`. |

## Build and test from source

You need the .NET SDK 11.0.100 or a later patch. From the root of this repository:

```bash
dotnet test lampglow/server/tests
dotnet build lampglow/server/source -c Release
cp lampglow/server/source/bin/Release/net11.0/lampglow.dll lampglow/server/dist/
```

The build also writes `source/messages.json`. Copy it to `client/source/server-part/messages.json` when you change a message, and build the client part again.
