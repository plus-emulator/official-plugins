# Battle pass: server part

The part of the battle pass that runs in the PlusEMU emulator. It keeps the seasons, the points of the players, the gold passes and the claimed rewards, and it pays the rewards. The [client part](../client/README.md) shows it all to the players.

Version 2.2.0.

## What you need

- PlusEMU v1.1.0 or later, with the plugin system.
- The client part of the battle pass in Volt.
- Access to the server: SSH on Linux, Remote Desktop on Windows.

Not sure where to type a command? See [Where you type things](../README.md#where-you-type-things).

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is next to `Plus Emulator.dll`. Make the folder when it is not there.

### Linux

Type these commands in a terminal on the server.

1. Download the server part and unpack it:

   ```bash
   cd /tmp
   curl -fLO https://github.com/plus-emulator/official-plugins/releases/download/battlepass-v2.2.0/battlepass-server-2.2.0.zip
   unzip -o battlepass-server-2.2.0.zip
   ```

   When the server says `unzip: command not found`, install it first with `sudo apt install unzip`.

2. Copy the plugin into the `plugins` folder of the emulator:

   ```bash
   sudo cp battlepass.dll /var/www/hotel/emulator/plugins/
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
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/releases/download/battlepass-v2.2.0/battlepass-server-2.2.0.zip -OutFile battlepass-server.zip
   Expand-Archive battlepass-server.zip -DestinationPath battlepass-server -Force
   ```

2. Copy the plugin into the `plugins` folder of the emulator:

   ```powershell
   Copy-Item battlepass-server\battlepass.dll C:\Hotel\emulator\plugins\
   ```

   You can also do this in File Explorer: copy `battlepass.dll` into `C:\Hotel\emulator\plugins`.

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

A notice shows each plugin. The line `battlepass` must show version 2.2.0 and the state `Active`.

### An emulator that you start by hand

When you start the emulator yourself in a window (not as a service), that window is the server console. There you can load the plugin without a restart: copy the DLL, then type `plugins reload` in the window, and check with `plugins list`.

### Next

Install the [client part](../client/README.md#install). The plugin makes its own tables at the first start. They all start with `plg_battlepass_`.

## The first season

When the hotel has no season at all, the plugin adds a small example season at the start: 10 tiers over 30 days, with credits, duckets, diamonds, two badges and some furni on both tracks. A furni that the hotel does not have becomes credits. Set the setting `example_season` to `false` to switch this off. A hotel that has seasons keeps them as they are.

The example season gets its id from the clock: the seconds since 1 January 2020, such as 218000000. So a new example season never takes the id of an old one, also after you deleted the old rows.

## Make your own season

You write the season into the tables of the plugin. Run the SQL in a database tool such as HeidiSQL, connected to the database `plus` (see [Where you type things](../README.md#where-you-type-things)):

| Table | Columns |
|---|---|
| `plg_battlepass_seasons` | `Id` (1 or more), `Name`, `StartsAt`, `EndsAt` (UTC). The season that has started and ends first runs. |
| `plg_battlepass_tiers` | `SeasonId`, `Level` (1, 2, 3 ...), `XpNeeded` (the points for this tier, counted from the start of the season). |
| `plg_battlepass_rewards` | `SeasonId`, `Level`, `Slot` (unique in the tier, over both tracks), `Track` (0 free, 1 gold), `Kind` (0 credits, 1 duckets, 2 diamonds, 3 furni, 4 badge), `Amount`, `FurniDefinitionId` (the id in `furniture`), `Badge` (a badge code). |

For example, a season of December with 2 tiers, and a gold reward of 5 diamonds at tier 1:

```sql
INSERT INTO plg_battlepass_seasons (Id, Name, StartsAt, EndsAt) VALUES (2, 'December', '2026-12-01 00:00:00', '2027-01-01 00:00:00');
INSERT INTO plg_battlepass_tiers (SeasonId, Level, XpNeeded) VALUES (2, 1, 100), (2, 2, 250);
INSERT INTO plg_battlepass_rewards (SeasonId, Level, Slot, Track, Kind, Amount, FurniDefinitionId, Badge) VALUES (2, 1, 1, 1, 2, 5, 0, '');
```

The plugin reads the season again once a minute, so you do not need to restart anything. To read it at once, type `:plugins restart battlepass` in the hotel chat as the owner. When the season or its tiers or rewards changed, the players who are online get the new season.

The plugin checks each reward row. It leaves out a row that the hotel would refuse, and writes one warning to the log: an amount below 1, a furni that the hotel does not have, more than 100 furni, or an empty badge code. The client does not show such a row. The plugin reads at most 200 tiers and 800 rewards of a season, and the log gets a warning when a season may have more. "Level up" buys the next tier in the list, so a gap in the tier numbers does no harm.

Give every season a new id, also after you delete an old season. A reward is paid once per season id, tier, slot and player, for ever. So a reused id does not pay the rewards that were paid before. Your own seasons can use small ids such as 1, 2 and 3.

Two seasons may overlap. Each season keeps its own points, gold passes and claims. When a short season runs inside a long one, the long one waits: players get points for the short season only, and the points of the long season come back when it runs again.

## Where the progress of players is kept

The plugin keeps the progress of the players in its own tables:

- `plg_battlepass_xp`: the points of a player in a season.
- `plg_battlepass_claims` and `plg_battlepass_gold_claims`: the claimed tiers.
- `plg_battlepass_gold_passes`: the gold passes.

An older version kept the points of one season in `plg_battlepass_progress`. The plugin still reads those points for their season, and stores them in `plg_battlepass_xp` at the next gain.

The plugin keeps the progress of each player who is online in memory, so points for chat and the other actions read no table. It reads the tables again at the next login, after a claim or a gold pass, and when the season or its tiers change. So a row that you change by hand reaches a player who is online at the next login.

## Settings

The settings are in the table `server_settings` with the key `plugin.battlepass.<name>`, for example `plugin.battlepass.gold_pass_price`. After a change, type `:update settings` in the hotel chat (as staff, in any room). A new price reaches the players who are online at once.

| Setting | Default | What it does |
|---|---|---|
| `gold_pass_price`, `gold_pass_currency` | 25, 5 | The price of the gold pass in the client. The currency is a type: -1 credits, 0 duckets, 5 diamonds or 103 points of the week. The hotel takes no other type, so a price in another type is not for sale, and the log gets a warning. A price of 0 stops the sale in the client. A season without gold rewards still sells the gold pass, so set the price to 0 for such a season. |
| `level_price`, `level_currency` | 5, 5 | The price of the next tier, in the same currency types. A price of 0 hides the "Level up" button. |
| `xp_per_chat`, `xp_per_minute_in_room`, `xp_per_achievement`, `xp_per_game_score` | 2, 5, 50, 10 | The points for each action. |
| `example_season` | true | Adds the example season when the hotel has no season. |

## Texts

The texts of the server part are in the table `server_locale` with the key `plugin.battlepass.<name>`. After a change, type `:update locale` in the hotel chat.

A text names its placeholders: `{level}` in `tier_reached`, `{season}` in `season_ended`, `{player}` and `{xp}` in `xp_given`, and `{player}` in `not_online`, `gold_pass_given`, `gold_pass_already` and `unknown_player`. Up to version 2.1.0 these texts used `{0}` and `{1}`. A hotel that ran an older version keeps its stored texts, so change `{0}` and `{1}` in those rows to the new names, then type `:update locale`.

## The gold pass

A player has the gold pass for one season. It ends with the season. A player who gets it later can claim the gold rewards of every tier already reached. There are three ways to get it:

- **The player buys it in the client.** The client asks first and names the price that the player confirmed. The plugin takes the price with a once-only key before it gives the gold pass, so a request that is repeated after a crash never takes the price twice. Both purchases (gold pass and tier) close 60 seconds before the season ends, so a payment never crosses the end of its season.
- **Staff type `:givegoldpass <name>`.** It needs the permission key `battlepass.staff`. The player may be offline.
- **Your website runs the RCON command** `battlepass.give_gold_pass` with the player id, for example after a payment on the website:

  ```json
  {"secret": "...", "command": "battlepass.give_gold_pass", "parameters": ["42"]}
  ```

  The answer is `given`, `already_active`, `no_season` or `unknown_player`.

## Staff commands

| Command | What it does |
|---|---|
| `:givepassxp <name> <amount>` | Gives points to a player who is online. The amount is 1 or more, and a season must run. |
| `:givegoldpass <name>` | Gives the gold pass of the running season. The player may be offline. |

Both commands need the permission key `battlepass.staff`. The emulator adds the key at the start. Give it to a rank with a row in `role_permissions`, then type `:update permissions` in the hotel chat:

```sql
INSERT INTO role_permissions (role_id, permission_key) VALUES (7, 'battlepass.staff');
```

Here `7` is the id of the rank in the table `roles`. A rank with the key `*` has all keys already.

## Update

1. Download the new `battlepass-server-<version>.zip` from the [releases](https://github.com/plus-emulator/official-plugins/releases) and unpack it, as in [Install](#install) step 1.
2. Copy the new `battlepass.dll` over the old one:
   - Linux: `sudo cp battlepass.dll /var/www/hotel/emulator/plugins/`
   - Windows: `Copy-Item battlepass-server\battlepass.dll C:\Hotel\emulator\plugins\ -Force`
3. Restart the emulator: `sudo systemctl restart plusemu` on Linux, `Restart-Service PlusEMU` on Windows. An emulator that you start by hand: type `plugins reload battlepass` in its window.
4. Check with `:plugins list` in the hotel chat that the new version is `Active`.

The tables, seasons and progress stay.

## Remove

1. Delete the plugin:
   - Linux: `sudo rm /var/www/hotel/emulator/plugins/battlepass.dll`
   - Windows: `Remove-Item C:\Hotel\emulator\plugins\battlepass.dll`
2. Restart the emulator, as in Update step 3.
3. Remove the client part too: see the [client README](../client/README.md#remove).

The tables `plg_battlepass_*` stay in the database, so the progress comes back when you install the plugin again.

## Messages between the parts

| Name | Direction | Content |
|---|---|---|
| `battlepass.season` | to the client | The season, its end, the tiers with the rewards of both tracks, the price of the gold pass and of a tier. |
| `battlepass.state` | to the client | The points, the tier, the gold pass, and the claimed tiers of each track. |
| `battlepass.claim` | request | A tier and a track. The answer is a `ClaimResult`. |
| `battlepass.buy_gold_pass` | request | The confirmed price. The answer is a `PurchaseResult`. |
| `battlepass.buy_level` | request | The next tier and the confirmed price. The answer is a `PurchaseResult`. |

A refused request answers with a code: `season_over`, `unknown_tier`, `not_reached`, `already_claimed`, `no_gold_pass`, `not_for_sale`, `price_changed`, `not_enough`, `already_active`, `already_reached`, `last_tier` or `reward_failed`.

`reward_failed` means that the hotel refused a reward of the claim, or did not give a gold pass that the player paid for. The log has the reason. The player can try again: a new try gives only what is still missing and never takes a price twice.

## Build from source

You need the .NET SDK 11.0.100 or a later patch. From the root of this repository:

```bash
dotnet build battlepass/server/source -c Release
cp battlepass/server/source/bin/Release/net11.0/battlepass.dll battlepass/server/dist/
```

The build uses the plugin SDK package in `packages/` of this repository (see `nuget.config`), so you do not need a copy of PlusEMU. The DLL has `plugin.json` inside it, so you copy only the one file. The build also writes `source/messages.json`: copy it to `client/source/server-part/messages.json` when you change a message, and build the client part again.

Only `battlepass.dll` goes into the emulator. The emulator brings the plugin SDK itself.
