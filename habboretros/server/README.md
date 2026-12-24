# HabboRetros votes: server part

The part of the HabboRetros votes that runs in the PlusEMU emulator. It keeps the API key and the signing secret, makes the vote link of each player, checks each vote with HabboRetros, pays the rewards, and keeps the streak of each player.

Version 1.1.0.

## What you need

- PlusEMU v1.10.0 or later (plugin SDK 1.5). An emulator with an older SDK does not load the plugin, and its log says which SDK it needs.
- The emulator server must reach `https://habboretros.com` (outgoing HTTPS, port 443).
- The client part of the HabboRetros votes in Volt.
- Access to the server: SSH on Linux, Remote Desktop on Windows.

Not sure where to type a command? See [Where you type things](../README.md#where-you-type-things).

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is next to `Plus Emulator.dll`. Make the folder when it is not there.

### Linux

Type these commands in a terminal on the server.

1. Download the server part and unpack it:

   ```bash
   cd /tmp
   curl -fLO https://github.com/plus-emulator/official-plugins/releases/latest/download/habboretros-server-1.1.0.zip
   unzip -o habboretros-server-1.1.0.zip
   ```

   When the server says `unzip: command not found`, install it first with `sudo apt install unzip`.

2. Copy the plugin into the `plugins` folder of the emulator:

   ```bash
   sudo cp habboretros.dll /var/www/hotel/emulator/plugins/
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
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/releases/latest/download/habboretros-server-1.1.0.zip -OutFile habboretros-server.zip
   Expand-Archive habboretros-server.zip -DestinationPath habboretros-server -Force
   ```

2. Copy the plugin into the `plugins` folder of the emulator:

   ```powershell
   Copy-Item habboretros-server\habboretros.dll C:\Hotel\emulator\plugins\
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

The line `habboretros` must show version 1.1.0 and the state `Active`.

### Next

1. Install the [client part](../client/README.md#install).
2. Give your rank the setup key, as in [Who may set it up](#who-may-set-it-up).
3. Type `:habboretros setup` and [connect to HabboRetros](../README.md#connect-to-habboretros).

The plugin makes its own tables at the first start. They start with `plg_habboretros_`.

## Who may set it up

The setup window, `:habboretros status` and `:habboretros reload` need the permission key `habboretros.setup`. The emulator adds the key at the start. Give it to a rank with a row in `role_permissions`, then type `:update permissions` in the hotel chat:

```sql
INSERT INTO role_permissions (role_id, permission_key) VALUES (9, 'habboretros.setup');
```

Use the id of your rank from the table `roles`: for example 9 is "Owner" in a new hotel. To take the key away, delete the row and type `:update permissions` again:

```sql
DELETE FROM role_permissions WHERE role_id = 9 AND permission_key = 'habboretros.setup';
```

The server checks the key for each request of the setup window: also a changed client cannot read or save the setup without it.

## Commands

| Command | Who | What it does |
|---|---|---|
| `:habboretros` | every player | Opens the vote window. |
| `:habboretros setup` | ranks with `habboretros.setup` | Opens the setup window. |
| `:habboretros status` | ranks with `habboretros.setup` | Asks HabboRetros for the state of the hotel and whispers it: the name, the status, the rank, the votes of today, the number of rewards and the last error. It also says how many rewards of votes are not paid yet, how many effects and refused rewards need a person, how many vote checks got no sure answer, and how many votes came back without a player. |
| `:habboretros reload` | ranks with `habboretros.setup` | Reads the settings and the rewards from the database again, after you changed them there. |

A player without the key who types `:habboretros setup`, `status` or `reload` gets the vote window, the same as `:habboretros`. The chat does not show the words as normal chat. This is a known limit: the plugin SDK gives one chat command one permission, so `:habboretros` cannot be open to every player and `:habboretros setup` only to some ranks.

## Settings

The setup window changes all settings. They are in the table `plg_habboretros_config`, in one row. After a change in the database, type `:habboretros reload`.

| Column | Default | What it does |
|---|---|---|
| `Slug` | empty | The name of the hotel in its HabboRetros address. |
| `ApiKey`, `Secret` | empty | The API key (`hrk_...`) and the signing secret (`hrus_...`). Only the server uses them. Keep the database safe: they are in plain text there. |
| `ApiBase` | `https://habboretros.com` | The address of HabboRetros. Keep the default. The setup window does not show it. |
| `Popup` | `daily` | When the vote window opens by itself: `daily` (at the first login of the day), `every_login`, or `never`. It opens only when the player can vote. |
| `PopupDelaySeconds` | 3 | Seconds after login before the window opens, 0 to 60. |
| `OpenIn` | `window` | Where the vote page opens: `window` (in the vote window) or `tab` (a new browser tab). Use `tab` when the vote page does not load in the window. |
| `Toolbar` | 1 | 1 shows the vote icon in the toolbar while the player can vote. |
| `GraceHours` | 48 | A vote within this many hours after the last vote keeps the streak, 30 to 72. A lower value counts as 30, because the next vote is possible only after 24 hours. |
| `BubbleAlert` | 1 | 1 tells players with a bubble when they can vote again. |
| `HotelName` | empty | The name of the hotel on HabboRetros. Save fills it in when the API key and the slug belong together. "Test connection" changes nothing. |

## Rewards

The rewards are in the table `plg_habboretros_rewards`. The tab "Rewards" of the setup window changes them. At most 30 rewards.

| Column | What it means |
|---|---|
| `Day` | 0: a reward for every vote. 2 to 365: a streak bonus on this day of the streak. |
| `Repeat` | For a streak bonus: 1 gives it again on every multiple of `Day`, such as day 7, 14 and 21. 0 gives it on that day only. Each reward follows its own `Repeat`, also when two rewards have the same day. |
| `Kind` | `currency`, `furni`, `badge` or `effect`. |
| `Currency`, `Amount` | For `currency`: the type (-1 credits, 0 duckets, 5 diamonds, or any other type of the hotel) and the amount, 1 to 1,000,000. For `furni`: the amount, 1 to 100. |
| `FurniId` | For `furni`: the id of the furni in the table `furniture`. |
| `Badge` | For `badge`: the badge code. It must be in `badge_definitions`. The plugin cannot check the code when you save, so check it yourself. A player gets each badge once only, and the window shows it only the first time. |
| `EffectId`, `EffectSeconds` | For `effect`: the avatar effect and how long the player has it. |

## How a vote is checked

The client part never says how a vote went. It only passes on the one-time token that HabboRetros gives the player after the vote. The server asks HabboRetros about that token and pays only when all of these hold:

- HabboRetros used up the token with this check (`consumed_now`).
- HabboRetros counted the vote.
- The vote is from this player. The vote link has the signed player ID, because a player can change their name and another player can take the old name. A vote from a link of version 1.0.2 or older has the name, and it still counts.
- This vote never paid before. Each vote has one row in `plg_habboretros_votes`, and each reward of a vote is paid at most once.

The plugin looks at the player of the vote first. So a player whose connection voted for another account learns why, also when the token was used already. Then it looks at the reason of HabboRetros (`already_used`, `vote_rejected` and the others), whatever `valid` says, because HabboRetros sends these reasons with `valid: true`.

A vote that pays nothing here still uses today's vote of the connection. So after a used token, a vote of another account or a vote without a player, the player cannot vote again until the next vote time of HabboRetros. The icon and the popup wait until then, and "Collect reward" ends for that vote.

When another account on the same connection brings in a counted vote first, HabboRetros uses it up, and its real owner could never bring it in. So the plugin saves that vote for its owner and pays it at once, or at the next login. The account that brought it in gets nothing. When the vote cannot be saved, a row for staff names the owner of the vote, as in [Checks without a sure answer](#checks-without-a-sure-answer). A vote without a player means that the signing secret, the slug or the clock of the server is wrong. The player sees "This hotel's vote setup needs a check", the log gets a warning, and `:habboretros status` counts it.

The vote link of each player is signed with the signing secret and is valid for 10 minutes. The server makes a new one at each click on "Vote now". Each player can check at most 5 votes a minute, so one player cannot use up the requests of the hotel's key. When HabboRetros asks the hotel to wait (HTTP 429), the plugin waits as long as HabboRetros asks. A call to HabboRetros stops after 3 seconds. It runs beside the plugin's queue, so slow checks of several players never wait for each other. The answer goes back to the client part as the message `habboretros.verified`. The plugin follows a redirect itself, and sends the API key only to `habboretros.com`, `www.habboretros.com` or the host of `ApiBase`. The next vote time comes from HabboRetros (`expires_at`). The setup window and `:habboretros status` show a fixed text for each error of HabboRetros, never the error text of HabboRetros itself, because that text could repeat a secret.

### Checks without a sure answer

Before the token goes to HabboRetros, the plugin writes a row into `plg_habboretros_attempts` with a hash of the token. The row goes away when the vote is saved, or when HabboRetros gives an answer that proves that nothing is owed.

When HabboRetros does not answer in time, it may still have counted the vote and used the token. Then the row stays, the log names the player, and `:habboretros status` counts it. The same happens:

- when the emulator stops in the middle of a check,
- when a counted vote cannot be saved in the database. When another account brought in the vote, the row names the owner of the vote,
- when another account brought in the vote and the hotel has no player with the ID or the name of the vote. Then the row has that value as `Username` and no player id.

The player can try again. When HabboRetros now says that the token was used, the row stays. An answer such as "wait", "wrong key", "wrong server" or "not valid" never removes the row either. The plugin never pays from `already_used` alone.

When the player logs in again within 24 hours, the plugin asks HabboRetros about the vote (see [Missed votes](#missed-votes)). When HabboRetros counted it, the plugin pays it and removes the row.

A row that is older than a day needs you. There is no command to remove a row. When you handled it, remove it in the database:

1. Look up the player: `SELECT TokenHash, Username, At, State FROM plg_habboretros_attempts;`
2. Check the votes of that player on HabboRetros.
3. Check whether the plugin paid that vote already, for example with a second token. `<id>` is the vote id of HabboRetros:
   - `SELECT VoteId, Username, VotedAt, Status FROM plg_habboretros_votes WHERE Username = '...';`
   - `SELECT VoteId, Line, Kind, Amount, State FROM plg_habboretros_grants WHERE VoteId = '<id>';`

   A reward that is `done` was paid. The plugin pays a reward that is `due` at the next login. Give the reward by hand only when HabboRetros counted the vote and these tables do not have it as `counted`.
4. Delete the row: `DELETE FROM plg_habboretros_attempts WHERE TokenHash = '...';` with the `TokenHash` of step 1.

### Rewards that did not arrive

Before it pays, the plugin writes each reward of the vote into `plg_habboretros_grants`, with the once-only key of the emulator. A later change of the rewards does not change these rows. When a reward fails for a while, for example because the emulator stopped, the row stays `due`. The plugin pays it again at the next login of the player and after the next vote, with the same key, so it never pays twice.

When the hotel refuses a reward, for example a badge that is not in `badge_definitions`, it would fail again at every login. So its row gets the state `failed`, and the log names the player and the reward. Fix the reward, give it by hand, then set the row to `done`.

The emulator saves the once-only key before it pays credits, points, furni or a badge. When it stops between these two steps, the plugin cannot know whether the reward arrived. Then it does not pay the reward again. The row gets the state `unsure`, the log names the player and the reward, and `:habboretros status` counts it. Check it, give it by hand if it is missing, then set the row to `done`. A badge has one key for all votes of a player, so a later vote with the same badge is `done` at once.

Effects have no once-only key, so the plugin tries each effect once only. When the player was offline at the vote, the plugin did not try it yet, and gives it at the next login. When a try had no sure result, the plugin never gives the effect again by itself. Its row gets the state `failed`, and the log names the player, the effect and its time. Give it by hand, then set the row to `done`.

### Missed votes

A player may close the vote page before it comes back to the hotel. At login the plugin sends the state at once, then asks HabboRetros (`votes/check`) whether the player has a vote of the last 24 hours. It asks with the player ID only, never with the internet address, because a shared address could pay the wrong player. When HabboRetros counted the vote and it never paid here, the plugin pays it like every other vote, and a bubble tells the player.

The plugin does not ask when it already paid a vote of the last 24 hours. The call runs beside the plugin's queue, so it never slows down a vote check. The plugin keeps each answer for 5 minutes, but forgets "not voted" when the player opens the vote page. It stops asking for a minute after a failed call, and asks at most 60 times a minute, so verify keeps half of the 120 calls a minute of the key. The window uses the last answer until the player votes, the next vote time comes, the connection settings change or the player logs out.

When a missed vote cannot be paid, for example because the database did not save it, the window shows "Collect reward". It opens the vote page again, and HabboRetros gives a new token for the same vote. The next login tries again too.

### Test votes

"Send a test vote" on HabboRetros gives a token with `test: true` and a negative vote id. The plugin pays the rewards of every vote for it, only to the player of the test vote, and only when that player has the key `habboretros.setup`. It saves the vote with the status `test`. The streak, the number of votes and the next vote time stay the same, and there is no streak bonus. [Test the rewards](../README.md#test-the-rewards) has the steps.

## Where the votes are kept

| Table | What it has |
|---|---|
| `plg_habboretros_votes` | One row per vote: the HabboRetros vote id, the player, the time, the status (`counted`, `pending`, `rejected`, `used` or `test`), the streak day and whether all its rewards are settled. `used` is a vote whose token was used before it reached this hotel. `test` is a test vote. |
| `plg_habboretros_grants` | One row per reward of a counted vote: the reward as it was at the vote, its once-only key, and its state (`due`, `done`, `failed` or `unsure`). `DuePlayer` holds the player while the row is `due`. `Untried` is 1 for an effect that the plugin did not try to give yet. |
| `plg_habboretros_attempts` | One row per vote check without a sure answer, for staff. It holds a hash of the token, never the token. |
| `plg_habboretros_players` | One row per player: the streak, the best streak, the number of votes, the last and the next vote time, and the last day of the popup. |

"Don't remind me this session" is kept in memory only. A new login starts without it. The state message has the id of the login, so the client part starts fresh also when Volt logs in again without a reload.

## Texts

The texts that the server part sends, such as the bubble "You can vote for {hotel} on HabboRetros again", are in the table `server_locale` with keys that start with `plugin.habboretros.`. Change a row and type `:update locale` in the hotel chat. Keep the names in `{}` as they are.

## Update

1. Download the new `habboretros-server-<version>.zip` from the [releases](https://github.com/plus-emulator/official-plugins/releases) and unpack it, as in [Install](#install) step 1.
2. Copy the new `habboretros.dll` over the old one:
   - Linux: `sudo cp habboretros.dll /var/www/hotel/emulator/plugins/`
   - Windows: `Copy-Item habboretros-server\habboretros.dll C:\Hotel\emulator\plugins\ -Force`
3. Restart the emulator: `sudo systemctl restart plusemu` on Linux, `Restart-Service PlusEMU` on Windows.
4. Check with `:plugins list` in the hotel chat that the new version is `Active`.

The plugin updates its own tables at the start and keeps all rows.

## Remove

1. Delete the plugin:
   - Linux: `sudo rm /var/www/hotel/emulator/plugins/habboretros.dll`
   - Windows: `Remove-Item C:\Hotel\emulator\plugins\habboretros.dll`
2. Restart the emulator, as in Update step 3.
3. Remove the client part too: see the [client README](../client/README.md#remove).

The tables `plg_habboretros_*` stay in the database, with the API key and the signing secret. Delete the row of `plg_habboretros_config` when you do not use the plugin any more.

## Messages between the parts

| Name | Direction | Content |
|---|---|---|
| `habboretros.state` | server to client | What the vote window shows: whether the hotel is set up, whether the player can vote and when next, whether a vote waits to be collected, the streak, the rewards of today and the bonuses, and whether to open the popup. |
| `habboretros.open` | server to client | Opens the vote window or the setup window, after `:habboretros`. |
| `habboretros.snooze` | client to server | "Don't remind me this session": no more vote again bubble until the next login. |
| `habboretros.link` | request | The signed vote link of the player. |
| `habboretros.verify` | client to server | The token from the vote page. |
| `habboretros.verified` | server to client | The answer to `habboretros.verify`: the token, the outcome, the rewards and the bonus that were paid now, the streak day, the next vote time and whether it was a test vote. |
| `habboretros.setup` | request | The settings and rewards for the setup window, with the key and the secret masked. Needs `habboretros.setup`. |
| `habboretros.save` | request | Saves the settings and rewards. An empty key or secret keeps the saved one. Needs `habboretros.setup`. |
| `habboretros.test` | request | Asks HabboRetros for the hotel with the given key and slug, or the saved ones, and says when the key belongs to another slug. It saves nothing. Needs `habboretros.setup`. |

No message to a client has the API key or the signing secret.

## Build and test from source

You need the .NET SDK 11.0.100 or a later patch. From the root of this repository:

```bash
dotnet test habboretros/server/tests
dotnet build habboretros/server/source -c Release
cp habboretros/server/source/bin/Release/net11.0/habboretros.dll habboretros/server/dist/
```

The build uses the plugin SDK and test packages in `packages/` of this repository (see `nuget.config`). The tests run the plugin in the fake hotel of `Plus.Plugin.Testing`, with a fake HabboRetros on a local port. The DLL has `plugin.json` inside it, so you copy only the one file. The build also writes `source/messages.json`: copy it to `client/source/server-part/messages.json` when you change a message, and build the client part again.
