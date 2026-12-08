# Fishing: server part

The part of fishing that runs in the PlusEMU emulator. It knows where the deep water is, picks the fish that bites, checks the timing of the strike and the fight, keeps the fish of each player, and pays for sold fish.

Version 1.1.0.

## What you need

- PlusEMU v1.6.0 or later (plugin SDK 1.3). SDK 1.3 lets a plugin show an effect on an avatar (the rod) and pay in every currency of the hotel. An emulator with an older SDK does not load the plugin. Its log then says `The plugin needs SDK 1.3. This emulator has SDK 1.2. Update the emulator.`
- The client part of fishing in Volt.
- Access to the server: SSH on Linux, Remote Desktop on Windows.

Not sure where to type a command? See [Where you type things](../README.md#where-you-type-things).

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is next to `Plus Emulator.dll`. Make the folder when it is not there.

### Linux

Type these commands in a terminal on the server.

1. Download the server part and unpack it:

   ```bash
   cd /tmp
   curl -fLO https://github.com/plus-emulator/official-plugins/releases/latest/download/fishing-server-1.1.0.zip
   unzip -o fishing-server-1.1.0.zip
   ```

   When the server says `unzip: command not found`, install it first with `sudo apt install unzip`.

2. Copy the plugin into the `plugins` folder of the emulator:

   ```bash
   sudo cp fishing.dll /var/www/hotel/emulator/plugins/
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
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/releases/latest/download/fishing-server-1.1.0.zip -OutFile fishing-server.zip
   Expand-Archive fishing-server.zip -DestinationPath fishing-server -Force
   ```

2. Copy the plugin into the `plugins` folder of the emulator:

   ```powershell
   Copy-Item fishing-server\fishing.dll C:\Hotel\emulator\plugins\
   ```

3. Restart the emulator, so it loads the plugin. Players are disconnected for a few seconds:

   ```powershell
   Restart-Service PlusEMU
   ```

4. Check that the plugin runs. Watch the log of the emulator:

   ```powershell
   Get-Content C:\Hotel\emulator\service\shawl_for_PlusEMU_rCURRENT.log -Tail 50 -Wait
   ```

   Wait for the line `Plugins: 1 of 1 are running`. Press `Ctrl+C` to stop watching.

### Check in the hotel

Log in to the hotel with the owner account, enter a room, and type in the chat:

```text
:plugins list
```

The line `fishing` must show version 1.1.0 and the state `Active`.

### Next

Install the [client part](../client/README.md#install). The plugin makes its own tables at the first start. They start with `plg_fishing_`. When the fish table is empty, it adds 14 example fish.

## Your own fish

The fish are in the table `plg_fishing_fish`. Run the SQL in a database tool such as HeidiSQL, connected to the database `plus` (see [Where you type things](../README.md#where-you-type-things)).

| Column | What it means |
|---|---|
| `Id` | 1 or more. Give every fish its own id, and do not use the id of a deleted fish again: players keep their fish by this id. |
| `Name` | The name players see, up to 48 characters. |
| `Rarity` | 0 common, 1 uncommon, 2 rare, 3 epic, 4 legendary. It sets the colour of the fish in the client. |
| `Chance` | How often the fish bites, against the other fish in the same water. A fish with 300 bites 100 times as often as a fish with 3. 0: it never bites. |
| `MinGrams`, `MaxGrams` | The lightest and the heaviest fish, in grams. Heavy fish are rare. |
| `Price`, `Currency` | The price of one fish, and the currency type: -1 credits, 0 duckets, 5 diamonds, or any other type of the hotel, such as 103 or a seasonal type. A price of 0 means the fish cannot be sold. |
| `Difficulty` | 1 (easy) to 10 (hard). A hard fish swims faster, dashes more, has a smaller beam of light and needs a longer fight. |
| `Shape` | 0 slim, 1 round, 2 long, 3 eel, 4 flat. |
| `Pattern` | 0 plain, 1 stripes, 2 spots, 3 scales, 4 glow. |
| `Colors` | Three colours: body, fins, belly. For example `#c77a3c,#8e4d22,#f6d9b8`. |
| `Image` | The item name of a floor furni, for example `petfood9` (Salmon). The client shows that furni, just like the catalogue does. Or a picture in the `img` folder of the client part, for example `fish/sea-turtle.png`. Or the address of your own picture, for example `https://example.com/fish/eel.png`. When it is empty, or the hotel does not have the furni, the client draws a simple fish from `Shape`, `Pattern` and `Colors`. |
| `Waters` | Optional. The item names of the water furni where the fish lives, split by commas, for example `bw_water_2`. Empty: every deep water. |
| `Enabled` | 1 or 0. A switched off fish does not bite any more. Players keep and sell the ones they have. |

For example, a rare fish that pays 25 duckets:

```sql
INSERT INTO plg_fishing_fish (Id, Name, Rarity, Chance, MinGrams, MaxGrams, Price, Currency, Difficulty, Shape, Pattern, Colors, Image, Waters, Enabled)
VALUES (20, 'Sunset Bass', 2, 60, 500, 2400, 25, 0, 6, 1, 1, '#ff8a3d,#c2451c,#ffe2c2', 'coralking_c18_tropicalfish', '', 1);
```

The plugin reads the fish again once a minute and sends a changed list to the players who are online. So you do not need to restart anything.

The plugin checks each row. It leaves out a fish with an empty name, a weight below 1 gram, a `MaxGrams` below `MinGrams`, or a rarity, shape or pattern outside the list. It writes one warning to the log for each such fish. It reads at most 500 fish, and sends the client parts only the fish that fit in one 64 KB message; it writes a warning when fish are left out.

To start without the example fish, set the setting `example_fish` to `false` before the first start, or delete them from the table. The plugin adds the example fish only when the table is empty.

## Where the fish of players are kept

The table `plg_fishing_catches` has one row per player and kind of fish: how many they have now (`Count`), their heaviest one (`BestGrams`), how many they caught and sold in total, and when they caught the first one.

A sale is paid once. When the emulator stops in the middle of a sale, the plugin finishes that sale at the next sale of the player, and never pays it twice.

## Settings

The settings are in the table `server_settings` with the key `plugin.fishing.<name>`, for example `plugin.fishing.rod_effect`. After a change, type `:update settings` in the hotel chat (as staff, in any room).

| Setting | Default | What it does |
|---|---|---|
| `water_furni` | `bw_water_2` | The item names of the furni that count as deep water, split by commas. `bw_water_2` is "Deep Water Patch". |
| `reach` | 1 | How many tiles a player may stand from the water. 1: on a tile next to it, also diagonal. |
| `rod_effect` | 158 | The avatar effect while a player fishes. The default is the Piñata stick (158), a long stick in the hand, because every hotel has it. The plugin comes with its own fishing rod effect (900): see [The fishing rod effect](#the-fishing-rod-effect). 0 shows no effect. The effect of the player before fishing comes back after. |
| `shortest_wait_seconds`, `longest_wait_seconds` | 4, 14 | The time before a fish bites is random between these two. |
| `strike_milliseconds` | 1600 | How long a player has to strike after the bite. |
| `example_fish` | true | Adds the 14 example fish when the fish table is empty. |

## The fishing rod effect

Habbo has no fishing rod effect, so the plugin brings one: a rod with a reel, a line and a float, in the hand of the avatar.

![The fishing rod in all 8 directions](../screenshots/rod-effect.png)

An effect is a file of the hotel, not of the plugin, so you add it once:

1. Copy the effect file from `hotel-files/effect/` to the effect folder of your hotel files. The two files are also in `fishing-hotel-files-1.0.0.zip` of the [latest release](https://github.com/plus-emulator/official-plugins/releases/latest). Use `FishingRod.hab` when your hotel serves `.hab` files (the Volt default), or `FishingRod.nitro` when it serves `.nitro` files.
2. Add this line to the list `effects` in `gamedata/EffectMap.json`:

   ```json
   { "id": "900", "lib": "FishingRod", "type": "fx", "revision": 1 }
   ```

3. Set `plugin.fishing.rod_effect` to `900` in the table `server_settings`, and type `:update settings` in the hotel chat.

The effect has the id 900 inside its file, so keep that id.

## Fair play

The server decides everything that matters. The client cannot pick its fish, its weight or its bite time.

- The server picks the fish and when it bites. A strike before the bite or after the strike time misses.
- A fight must last at least as long as the fish needs to be reeled in. A faster "catch" counts as an escape.
- A player who walks away from the water, leaves the room or logs out loses the fish on the line.
- Only the server pays, and only for fish that the player has.

## Update

1. Download the new `fishing-server-<version>.zip` from the [releases](https://github.com/plus-emulator/official-plugins/releases) and unpack it, as in [Install](#install) step 1.
2. Copy the new `fishing.dll` over the old one:
   - Linux: `sudo cp fishing.dll /var/www/hotel/emulator/plugins/`
   - Windows: `Copy-Item fishing-server\fishing.dll C:\Hotel\emulator\plugins\ -Force`
3. Restart the emulator: `sudo systemctl restart plusemu` on Linux, `Restart-Service PlusEMU` on Windows.
4. Check with `:plugins list` in the hotel chat that the new version is `Active`.

## Remove

1. Delete the plugin:
   - Linux: `sudo rm /var/www/hotel/emulator/plugins/fishing.dll`
   - Windows: `Remove-Item C:\Hotel\emulator\plugins\fishing.dll`
2. Restart the emulator, as in Update step 3.
3. Remove the client part too: see the [client README](../client/README.md#remove).

The tables `plg_fishing_*` stay in the database, so the fish of the players come back when you install the plugin again.

## Messages between the parts

| Name | Direction | Content |
|---|---|---|
| `fishing.fish` | server to client | All fish: name, rarity, look, weight range, difficulty, price and whether it still bites. Sent at login and when the list changes. |
| `fishing.bucket` | server to client | The fish of the player: per kind the count, the heaviest and the total caught. |
| `fishing.spot` | server to client | Whether the player stands next to deep water, and whether their rod is out. |
| `fishing.angler` | server to client | What a player in the room does: waiting, fighting, caught (with fish and weight) or escaped. |
| `fishing.cast` | request | Casts the line. The answer has the cast number, the time to the bite, the time to strike and the water tile that the avatar turns to, or an error. |
| `fishing.strike` | request | Strikes. The answer has the fight: rarity, shape, difficulty, a random seed, the reel time, the escape time and the size of the beam. |
| `fishing.land` | request | Ends the fight, caught or escaped. The answer has the fish, its weight, and whether it is a new kind or a record. |
| `fishing.reel` | client to server | Takes the line out of the water. |
| `fishing.sell` | request | Sells all fish of one kind, or all fish with 0. The answer has the number sold and what was paid per currency. |

## Build and test from source

You need the .NET SDK 11.0.100 or a later patch. From the root of this repository:

```bash
dotnet test fishing/server/tests
dotnet build fishing/server/source -c Release
cp fishing/server/source/bin/Release/net11.0/fishing.dll fishing/server/dist/
```

The build uses the plugin SDK and test packages in `packages/` of this repository (see `nuget.config`). The tests run the plugin in the fake hotel of `Plus.Plugin.Testing`. The DLL has `plugin.json` inside it, so you copy only the one file. The build also writes `source/messages.json`: copy it to `client/source/server-part/messages.json` when you change a message, and build the client part again.
