# Translator: server part

The part of the Translator that runs in the PlusEMU emulator. It keeps the language of each player, asks Azure for the translation of chat lines and of the texts of the hotel, counts the characters and sends each translation to the players who need it. A player gets a translation of chat only for a line that the hotel sent to them. This respects tents, the chat distance of the room, Wired rules and ignore lists.

Version 1.0.0.

## What you need

- PlusEMU v1.28.0 or later. It has plugin SDK 1.9. An emulator with an older SDK does not load the plugin, and its log says which SDK it needs.
- An Azure account with a Translator resource. The free plan is enough to start.
- The emulator server must reach `https://api.cognitive.microsofttranslator.com` (outgoing HTTPS, port 443), or the address of your own resource. The plugin connects directly and does not use a proxy.
- For [hotel texts](#hotel-texts), the emulator server must also reach the text files of your hotel over HTTPS.
- Access to the server: SSH on Linux, Remote Desktop on Windows.

Players see translations only when the [client part](../client/README.md) is in your Volt client, so install both parts. The plugin translates for each player whose client says that it is ready or asks for hotel texts, and a player can change their client to do so. The [limits](#limits-and-cost) protect you, so keep them on.

Not sure where to type a command? See [Where you type things](../README.md#where-you-type-things).

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is next to `Plus Emulator.dll`. Make the folder when it is not there.

1. Download `translator.dll` into the `plugins` folder of the emulator, and restart the emulator. Players are disconnected for a few seconds.

   Linux, in a terminal on the server:

   ```bash
   sudo curl -fL -o /var/www/hotel/emulator/plugins/translator.dll https://github.com/plus-emulator/official-plugins/raw/main/translator/server/dist/translator.dll
   sudo systemctl restart plusemu
   ```

   Windows, in PowerShell as Administrator:

   ```powershell
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/raw/main/translator/server/dist/translator.dll -OutFile C:\Hotel\emulator\plugins\translator.dll
   Restart-Service PlusEMU
   ```

2. Type `:plugins list` in the chat of any room, as staff. The line `translator` must show version 1.0.0 and the state `Active`.

The first start adds the settings to the table `server_settings` and makes the tables of the plugin. Nothing goes to Azure until you set a key.

## Connect to Azure

1. Log in to the [Azure portal](https://portal.azure.com), type `Translators` in the search bar at the top, choose **Translators** and then **Create**.
   - **Region:** `Global`, or a region near your server.
   - **Pricing tier:** `Free F0` to start. An Azure subscription can have one free Translator resource.
2. Open the new resource and go to **Keys and Endpoint**. Copy **KEY 1** and look at **Location/Region**.
3. Save the key. These two ways keep it out of the history of your commands.

   **On a Linux server**, in a terminal. Paste the key when the command asks for it, and press Enter. The terminal does not show the key.

   ```bash
   read -rsp 'Azure key: ' key && echo "UPDATE server_settings SET value = '$key' WHERE \`key\` = 'plugin.translator.azure_key';" | sudo mariadb plus; unset key
   ```

   `plus` is the database name that the installer uses.

   **In HeidiSQL**, for Windows and Linux servers. Open the table `server_settings`, go to the **Data** tab, find the row `plugin.translator.azure_key`, put the key in the column `value` and save the row.

   The key is then in the database and in every backup of it. Other ways leave more copies:

   - SQL that you type in the `mariadb` program stays in `.mariadb_history` or `.mysql_history` in your home folder.
   - A command with the key in it, such as `mariadb -e "..."`, stays in the history of the terminal, for example `.bash_history`.
   - A query that you run in HeidiSQL can stay in its query history.

   If the key is in one of these places, choose **Regenerate Key 1** in the Azure portal and save the new key.

4. When **Location/Region** is not `global`, save it too, for example:

   ```sql
   UPDATE server_settings SET value = 'westeurope' WHERE `key` = 'plugin.translator.azure_region';
   ```

5. Set your languages. `hotel_language` is the language of your hotel texts, and of a player who did not pick a language:

   ```sql
   UPDATE server_settings SET value = 'en,nl,de' WHERE `key` = 'plugin.translator.languages';
   UPDATE server_settings SET value = 'nl' WHERE `key` = 'plugin.translator.hotel_language';
   ```

6. Type `:update settings` in the hotel chat. The plugin uses the new values at once, without a restart.
7. Type `:translator`. The first line must say `Chat translation: on`. For other answers, see [What the state means](#what-the-state-means). The plugin finds out whether Azure accepts the key at the first text that it translates.
8. To translate the interface, the furni names and the catalogue too, follow [Turn hotel texts on](#turn-hotel-texts-on).

### The endpoint

Keep the default of `azure_endpoint` unless you need another address:

| Address | Use it when |
|---|---|
| `https://api.cognitive.microsofttranslator.com` | The default. Azure chooses the data centre. |
| `https://api-eur.cognitive.microsofttranslator.com` | Azure must handle the texts in Europe. `api-nam` is for the Americas and `api-apc` for Asia Pacific. |
| `https://<name>.cognitiveservices.azure.com/translator/text/v3.0` | Your resource has its own address. Add the path `/translator/text/v3.0` to the address that the portal shows. |

The plugin sends the key only to an `https` address that ends in `.microsofttranslator.com` or `.cognitiveservices.azure.com`. The address must have only plain ASCII characters. The plugin refuses every other address, except an `http` address of the server itself, which is for tests.

## Who may see the state

`:translator` needs the permission key `translator.status`. The emulator adds the key at the start. Give it to a rank with a row in `role_permissions`, then type `:update permissions` in the hotel chat:

```sql
INSERT INTO role_permissions (role_id, permission_key) VALUES (9, 'translator.status');
```

Use the id of your rank from the table `roles`: for example 9 is "Owner" in a new hotel. To take the key away, delete the row and type `:update permissions` again:

```sql
DELETE FROM role_permissions WHERE role_id = 9 AND permission_key = 'translator.status';
```

## Command

| Command | Who | What it does |
|---|---|---|
| `:translator` | ranks with `translator.status` | Whispers four lines: the state of chat translation with the mode and whether a key is set, the languages, the numbers of characters, and the state of hotel texts. The numbers are the characters and calls of this month for chat and hotel texts together, and the characters of chat of this day. |

### What the state means

The first line of `:translator` starts with `Chat translation:`, and the last line starts with `Hotel texts:`. Each of the two goes on with one of these states:

| State | What it means |
|---|---|
| `on` | New lines or new hotel texts are translated. |
| `off, because ...` | A setting stops the translation. The line names the setting. |
| `at the limit in monthly_characters` | A chat line did not fit in the rest of the month. Until the next month, players get only translations of chat that the plugin remembers and saved translations of hotel texts. |
| `at the limit in daily_characters` | Only in the line of chat. A chat line did not fit in the rest of the day. Until midnight, UTC time, players get only translations of chat that the plugin remembers. Hotel texts go on. |
| `at the limit for hotel texts in monthly_characters` | Only in the line of hotel texts. Some new hotel texts did not fit in their half of the month, so they stay in the language of the hotel. Saved translations still work, and a smaller text can still fit. Chat goes on. The state ends with the next month, UTC time, or when you change `monthly_characters`. After a restart of the emulator, the line says `on` until new texts do not fit again. |
| `at the limit in ui_daily_characters` | Only in the line of hotel texts. Some new hotel texts did not fit in the rest of the day, so they stay in the language of the hotel. Saved translations still work, and a smaller text can still fit. Chat goes on. The state ends after midnight, UTC time, or when you change the setting. After a restart of the emulator, the line says `on` until new texts do not fit again. |
| `paused until ...` | Azure refused a call or did not answer well. See [When Azure says no](#when-azure-says-no). |

The state does not show the limits of a minute, because they end by themselves.

When hotel texts are not off, the last line also shows:

- how many texts the plugin knows, and from how many files. It also says `and the catalogue`, but only while the plugin uses the texts of the catalogue. It does not say so while the plugin cannot read the catalogue, or for a short time after an update of the catalogue. While the plugin reads the files or the catalogue, it says `The texts are being read` for a moment.
- the characters of hotel texts of this day, with the limit in `ui_daily_characters`.
- the characters of hotel texts of this month. Their limit is half of `monthly_characters`.
- `Not read:` with the address of each file that the plugin could not read or does not accept. After the files, it says `the catalogue` when the plugin could not read the catalogue. See [When a file fails](#when-a-file-fails) and [When the catalogue fails](#when-the-catalogue-fails).

## Settings

The settings are in the table `server_settings` with the key `plugin.translator.<name>`. After a change, type `:update settings` in the hotel chat.

| Setting | Default | What it does |
|---|---|---|
| `mode` | `Chat` | What is translated. `Off`: nothing. `Chat`: only chat. `Ui`: only [hotel texts](#hotel-texts), such as the interface. `Both`: chat and hotel texts. |
| `azure_key` | empty | The key of your Translator resource. It is plain text in the database. Without a key, nothing is translated. |
| `azure_region` | empty | The region of the resource, such as `westeurope`. Leave it empty for a global resource. |
| `azure_endpoint` | `https://api.cognitive.microsofttranslator.com` | The address of Azure Translator. See [The endpoint](#the-endpoint). |
| `languages` | `en,da,de,es,fi,fr,it,nl,pt,tr` | The languages that players can pick, as [language codes of Azure](https://learn.microsoft.com/azure/ai-services/translator/language-support) with commas between them. The plugin leaves out a code that is not a language code. Once Azure has sent its list of languages, the plugin also leaves out codes that are not in it. The log names each code that is left out. For a text of 32 characters or more, it shows only the length, because the text can be a key in the wrong setting. When Azure does not send the list, the plugin asks again about once a minute. |
| `hotel_language` | `en` | The language of your hotel texts, and of a player who did not pick one. Players with this language get the hotel texts as they are. The plugin offers it also when it is missing in `languages`. |
| `monthly_characters` | 1900000 | The most characters that go to Azure in a month, in UTC time, for chat and hotel texts together. Hotel texts use at most half of it, and chat can use everything that is left. 0 means no limit, so then nothing protects the free plan. |
| `daily_characters` | 100000 | The most characters that go to Azure in a day, in UTC time, for chat lines only. Hotel texts do not count here. 0 means no limit. |
| `ui_daily_characters` | 0 | The most characters of hotel texts that go to Azure in a day, in UTC time. 0 means no own limit. Set a number to spread hotel texts over more days. Hotel texts always count in `monthly_characters`. |
| `characters_per_minute` | 30000 | The most characters that go to Azure in 60 seconds. Hotel texts use at most half of it, and chat can use all of it. 0 means no limit. |
| `player_characters_per_minute` | 600 | The most characters of the lines of one player that go to Azure in 60 seconds. A line counts once here, also when it is translated to many languages. 0 means no limit. |
| `player_texts_per_minute` | 3000 | The most hotel texts that one player can ask for in 60 seconds, also when the translation is saved already. The plugin tells the client this number, and the client asks for the rest later. 0 means no limit. |
| `player_text_characters_per_day` | 50000 | The most characters of hotel texts that go to Azure in a day, in UTC time, because one player asked for them. Saved translations do not count. 0 means no limit. |
| `text_files` | empty | The addresses of the text files of your hotel, with spaces, commas or line breaks between them. See [Hotel texts](#hotel-texts). |
| `translate_whispers` | `true` | `false` keeps whispers out of Azure. |
| `timeout_ms` | 1500 | How long a translation of chat may take, in milliseconds: 300 to 5000. A later answer is dropped, because the chat has moved on. A call for hotel texts always gets 10 seconds. |
| `cache_lines` | 20000 | How many translations of chat the plugin remembers, 0 to 200000. One line in two languages counts as two. A high number needs more memory. |
| `cache_minutes` | 720 | How long the plugin remembers a translation of chat, in minutes. Older ones leave the memory within a minute. |

## Hotel texts

Hotel texts are the texts that your hotel has itself: the interface, the names and descriptions of furni and products, and the names and texts of the catalogue pages that every player can open. With `mode` on `Ui` or `Both`, a player with another language than `hotel_language` gets them translated.

### How it works

1. The plugin reads the text files in `text_files` and the catalogue, and remembers the texts.
2. The client of a player never sends a text. It sends only a hash, a short code that the plugin and the client compute from the text.
3. The plugin translates a text only when the hash belongs to a text that it read itself. So a player cannot use your key for texts of their own.
4. It saves each translation in the table `plg_translator_texts` for ever, so a text costs characters once per language.
5. Only texts that a player really sees are translated. The first players of a language see some texts in the language of the hotel until the translations are there.

### Turn hotel texts on

1. Set `hotel_language` to the language of your texts, if you did not do that yet.
2. Save the addresses of your text files. For a hotel that is made with the PlusEMU installer, use this list with your own domain:

   ```sql
   UPDATE server_settings SET value = 'https://your-hotel.example/hotel-files/gamedata/ExternalTexts.json https://your-hotel.example/hotel-files/gamedata/UITexts.jsonc https://your-hotel.example/hotel-files/gamedata/hotel-texts.json https://your-hotel.example/hotel-files/gamedata/wired-texts.json https://your-hotel.example/hotel-files/gamedata/introduction-task-texts.json https://your-hotel.example/hotel-files/gamedata/ProductData.json https://your-hotel.example/api/gamedata/furnidata' WHERE `key` = 'plugin.translator.text_files';
   ```

   **Use the same addresses as your client.** They are in `configuration/renderer-config.json` in the folder of your client. A text that the client loads from another file gets no translation. These keys have the addresses:

   | Key in `renderer-config.json` | What it has |
   |---|---|
   | `external.texts.url` | The files with the texts of the interface. Take every address of this list. With a language pack of the installer, the list also has files in `/hotel-files/language/`. |
   | `furnidata.url` | The names and descriptions of furni. |
   | `productdata.url` | The names and descriptions of products. |

   `${gamedata.url}` in an address stands for the value of the key `gamedata.url`. Write the whole address, and leave out `?t=%timestamp%`.
3. Set the mode. `Both` translates chat and hotel texts, `Ui` only hotel texts:

   ```sql
   UPDATE server_settings SET value = 'Both' WHERE `key` = 'plugin.translator.mode';
   ```

4. Type `:update settings` in the hotel chat, and then `:translator`. The last line must say `Hotel texts: on` with the number of known texts.

The catalogue needs no address. The plugin gets it from the emulator, and reads it again within about a minute after you update it. From the moment the plugin sees the update until it has read the new catalogue, it does not know the texts that only the catalogue has. This is short, and the log has no warning about it. When a player asks for such a text in this time, the plugin handles it within about a second after it has read the catalogue, and the player does not need to ask again. The texts of the files work all the time.

The plugin does not translate the texts of every page:

- **Pages that need a permission or a club level** are not translated, so that their texts stay private. All pages below them are not translated either.
- **A page that is switched off but visible** is a name in the menu that nobody can open. Only this name is translated. The pages below it are translated as usual.
- **A page that is switched off and hidden** is not translated, and neither are the pages below it.

A text that is also on an open page or in a text file is translated.

The plugin reads the files when it starts, and then again once a day. It also reads them at once when you change `text_files` or turn hotel texts on, and type `:update settings`. So a text that you change in a file is known after a day at the latest. To use it at once, restart the emulator.

### Rules for the addresses

- An address starts with `https://`. An address with `http://` works only for the emulator server itself, such as `http://localhost/...`.
- An address has no user name and no password. A query such as `?token=...` works, and the plugin never shows it.
- The plugin does not follow a redirect. Write the address that the file really has.
- The plugin reads the first 20 addresses. Each file has at most 32 MB and must arrive within 30 seconds.
- One value, name or comment in a file has at most 1 MB. When one is longer, the plugin does not read the file.
- A file is JSON. Comments and a comma after the last entry are fine.

The plugin holds at most 300,000 texts with 16,000,000 characters together. When a hotel has more, the log has one warning and the rest is not translated.

### When a file fails

The log has one warning with the address and the reason, such as `status 404`. The last line of `:translator` names the file after `Not read:`. The texts of the other files work. When the plugin read the file before, the texts from that time work too. The plugin tries a failed file again about every 10 minutes. It does not try an address that breaks a rule. Correct that one in `text_files`.

While a file fails, or while the plugin cannot read the catalogue, the plugin does not answer a text that it does not know. The text can be in the part that is missing. So when an address never works, correct it or remove it from `text_files`. Otherwise players never get an answer for unknown texts, and their clients ask for them again at each visit.

### When the catalogue fails

The last line of `:translator` says `the catalogue` after `Not read:`, and the log has one warning of the plugin. There is no second warning until the plugin has read the catalogue again. The texts of the files work. The texts that only the catalogue has are not translated until the plugin can read it again, also when they were translated before. The reason is that a page can be closed in the new catalogue, and then its texts must stay private.

- **A page is too large.** The emulator cannot give the catalogue to plugins when one page has more than 1 MB of text. Look in the emulator log for `Plugins cannot read the catalogue`. That line has the id of the page. The plugin does not ask for the pages again until the hotel loads another catalogue. Make the texts of this page shorter. They are in the column `text` of the table `catalog_page_texts`. `page_id` is the id of the page, and `slot` is the place of the text on it. Then type `:update catalog` in the hotel chat. The plugin reads the new catalogue within about a minute.
- **The log has no such line.** The plugin tries again about once a minute. When `:translator` still says `the catalogue` after some minutes, restart the emulator.

### Texts that stay as they are

- Values that the client uses itself: addresses, commands, file names, and texts with `${`, `%{` or `<!` in them.
- Texts without a letter, texts longer than 4,000 characters, and texts with two or more links. A text with only parameters and no word, such as `%hours%h`, is not sent to Azure either.
- Texts longer than half of `characters_per_minute`, counted as they go to Azure. With the default, this is 15,000 characters, so it matters only when you set a low limit.
- Parameters in a text, such as `%name%`. Names in braces, such as `{reason}`, stay as they are too. So do a unit of 1 to 3 letters or digits right after a parameter, such as `%hours%h`, and joined parameters, such as `%from%-%to%`. In scripts that are written without spaces, such as Chinese or Thai, and in Korean, letters after a parameter are never a unit. The rest of the text is translated.
- Texts of [catalogue pages that are not open to every player](#turn-hotel-texts-on).
- Placeholder texts of furni, such as `hween_c21_chair desc` or `bc_quartercircle_6 name`. Such a text is only the code name of the furni with `desc` or `name` after it.
- Texts for which the translation is not safe to show. The plugin checks that each translation has the same parameters, such as `%name%` and `{reason}`, and the same HTML tags as the text, that it has no more `<` or `{` characters than the text, that it has no control characters, and that it is not an address or a command. A character code with a number, such as `&#33;` or `&#x21;`, can be in the translation only when the text has the same code, and not more often than there. When a translation breaks a rule, the plugin saves that the text has none, so it does not cost characters again. It checks a saved translation in the same way before it sends it.
- Texts for which Azure gave an empty answer. The plugin does not save this, and asks Azure again after the next restart of the emulator.

To let the plugin translate a text again, delete its row from `plg_translator_texts`. To start again with one language, such as German, delete all its rows:

```sql
DELETE FROM plg_translator_texts WHERE Id LIKE '%>de:%';
```

The new translations cost characters again. Players can see the old ones for longer, because their client keeps them too.

### What is not translated

This version has these limits:

- Names that the hotel keeps in its database and not in a text file: the names of navigator categories, the banners on the front page of the catalogue, room names and group names.
- A few fixed English words of the Volt client that are in no text file.
- Short notices that the client shows before the translation is there, such as the notice about chat monitoring when a player enters a room.

A translated word can be longer than the original, so a small button can cut it.

## Limits and cost

### How the plugin protects the free plan

The free plan of Azure (F0) has 2,000,000 characters a month. Before every call, the plugin checks `monthly_characters`. The default is 1,900,000, so the plugin stops before the free plan is used up.

- **Chat always has room.** Hotel texts use at most half of the month. With the default, that is 950,000 characters. Chat can use everything that hotel texts leave.
- **The first days cost the most.** The plugin translates each hotel text once per language and saves it. So the first days use most characters, and later months use few.
- **The plugin counts only its own calls.** When another program uses the same Translator resource, lower `monthly_characters` by the characters that this program needs.

Azure counts the characters of each text once for each language that it is translated to. "Hello" for players who read German and Italian is 10 characters. The plugin counts the same way. Most emojis count as 2 characters or more.

Two settings stay just below the limits of the free plan:

| Limit of the free plan | Setting | Default |
|---|---|---|
| 2,000,000 characters a month | `monthly_characters` | 1,900,000 |
| about 33,300 characters a minute | `characters_per_minute` | 30,000 |

When a chat line does not fit in the rest of the day or the month, that limit is reached. From then on no new line is translated, also not a shorter one, until the next day or month or until you change the limit. At the limit of the month, no new hotel texts are translated either. The limit of the day, `daily_characters`, is only for chat, so hotel texts go on.

Lines that the plugin remembers and hotel texts that it saved are still translated, and they cost nothing. A new month starts at 0, in UTC time.

With a paid plan, set `monthly_characters` to the amount that you want to pay for, and raise `daily_characters` too. 0 means that the limit is off. Check the current limits and prices on the [Azure page about Translator limits](https://learn.microsoft.com/azure/ai-services/translator/service-limits).

### How much chat this is

These numbers are for lines of 30 characters that are translated to one language. With two languages, the characters last half as long.

| Characters | Chat lines |
|---|---|
| 2,000,000, the free plan for a month | about 66,000 a month, or 2,200 a day |
| 100,000, the default for chat in a day | about 3,300 a day |

### How the limits stop misuse

A few players can say long lines on purpose to use up your characters. Two limits are there for that:

- `player_characters_per_minute` is for one player. With the default of 600, a player gets 3 lines of 200 characters translated in a minute, or 20 lines of 30.
- `daily_characters` is for a group. It takes 34 players to say 100 translated lines of 200 characters a minute. That is 20,000 characters a minute for one other language. Without this limit, the 1,900,000 characters of the month are gone after 95 minutes. With it, the group uses up the 100,000 characters of the day after 5 minutes. Then the whole hotel gets no new translations of chat until the next day, but the rest of the month stays.

When chat reaches its limit every day, the characters of the month last 19 days. They last 9 and a half days when hotel texts used their whole half of the month.

### How many hotel texts this is

**A whole hotel** has about 300,000 characters of hotel texts for one language, with all furni in the catalogue. Hotel texts can use 950,000 characters of the month with the default. That is enough for a whole hotel in three languages in one month. After that, hotel texts cost nothing until the hotel gets new texts.

Hotel texts have no limit for a day by default. These limits count for them:

- **The month.** Hotel texts use at most half of `monthly_characters`. When a text does not fit in this half, it stays in the language of the hotel until the next month. A smaller text can still fit. Chat goes on. When chat has used more than the other half, hotel texts get only what is left of the month.
- **The minute.** Hotel texts use at most half of `characters_per_minute`, so chat always has room. With the default, that is 15,000 characters. Texts that do not fit in this minute wait and go to Azure later.
- **One player.** `player_text_characters_per_day` keeps one player from using up the half of the month for all others. The default is 50,000 characters, about 1,250 new texts of 40 characters. A text counts only for the first player who asked for it and had room. When a text does not fit for a player, another player can still get it translated. Then it is saved, and the first player gets it too. In a hotel with few players, raise this limit to translate faster. The count is in memory, so a restart of the emulator sets it back to 0.

To spread hotel texts over more days, set `ui_daily_characters`. For example, with 30000 a whole hotel in one language takes at least 10 days. New texts that do not fit in the day keep the language of the hotel until a later day.

More about texts that wait, and about the cost:

- A text waits at most 5 minutes. The oldest texts go first, but a smaller text can pass a large one that does not fit yet. A text that waited 5 minutes is dropped and costs nothing. The client asks for it again later.
- A waiting text that the plugin does not know any more is dropped too, for example because its catalogue page was closed. It does not go to Azure and costs nothing. When the page closes just before a call, the plugin does not make the call, and the clients ask again for its other texts. When the page closes while the text is at Azure, the plugin saves and counts the translation, but sends it to nobody.
- At most 5,000 texts wait at the same time. This protects the memory of the plugin. You cannot change this number.
- The texts that wait count in the limits of the player, the day and the half of the month, as if they were translated already. So a player never has more characters waiting than are left of their day. A text that does not fit does not wait, and the client asks for it again later.
- A parameter such as `%name%` or `{reason}` costs about 33 characters more, because the plugin marks it so that Azure does not change it. A unit is inside the same mark, and joined parameters such as `%from%-%to%` have one mark together.

### What counts

- A call counts when it goes to Azure. When Azure says how many characters it counted, the plugin takes that number over, up to two times its own number.
- A call does not count when Azure refuses it (400, 401, 403, 404 or 429) or when the plugin cannot connect to Azure. The player gets the characters back too.
- A call without an answer in time, a lost connection and an error of Azure (500 and higher) do count, because Azure may have translated the text.

These lines never go to Azure:

- a line that only players with the language of the speaker hear
- a line for which every player who hears it and needs a translation is idle
- a line of which every player who needs a translation hides a word with their own word filter
- a line with fewer than two letters, such as `?` or a smiley
- a line that starts with `:`, because it looks like a command

## When Azure says no

The plugin does not try the call for a line again. The client asks for a hotel text again later. Chat and hotel texts share each pause. After these answers it stops asking for a while. `:translator` shows the pause and the reason:

| What happened | Pause |
|---|---|
| Azure got too many calls (429) | as long as Azure says, between 1 second and 1 hour, or 60 seconds when Azure does not say |
| The free plan is used up, or the resource is blocked (403) | 1 hour |
| Azure did not accept the key or the region (401) | 10 minutes, with one warning in the log |
| Five failures in a row, such as no answer in time | 30 seconds |

A change of the key, the region or the endpoint ends the pause.

## When a translation is not shown

Azure can translate a chat line of which a player then sees no translation. These are the reasons:

- The player left the room, became idle, turned translations off or picked another language before the translation went out.
- You turned off the translation of chat or whispers before the translation went out, or changed the key, the region or the endpoint while the plugin checked it.
- The translation has a word that the hotel bans players for.
- The word filter of the hotel, or the own word filters of the players, cannot check the line or the translation. The log then has a warning, at most one a minute.
- The player hides a word of the line with their own word filter. The line then stays as it is, so that the translation does not show the hidden word. When every reader of a language hides a word of the line, the plugin does not ask Azure for this language.
- The player watches the room as a spectator. Spectators see only the original line.
- The hotel cannot send the message to the client of a player. The log then has a warning, at most one a minute. The other players still get the translation.

When Azure translated the line, its characters count.

When a player hides a word that is only in the translation, the player gets the translation with `Bobba` in the place of the word.

## Where the data is

| Table | What it has |
|---|---|
| `plg_translator_choice` | One row for each player who picked a language: the language, and whether the player wants translations of chat. |
| `plg_translator_usage` | One row for each month: the characters, how many of them were for hotel texts, and the calls. The plugin saves it within a second after a change and when it stops. At the stop, it waits up to 3 seconds for the calls that still run, so that it can save the count of Azure. A call without an answer by then counts with all its characters. After a crash, at most about the last second is missing. |
| `plg_translator_usage_day` | One row for each day: the characters, and how many of them were for hotel texts. The plugin saves it at the same times. |
| `plg_translator_texts` | One row for each hotel text and language. `Id` has the hotel language, the language of the translation and the hash of the text, such as `en>de:0123456789abcdef`. So after a change of `hotel_language`, the plugin translates the texts again from the new language. `Text` has the translation. It is empty when the text has no translation that can be shown. The table has no data of players. The rows stay for ever, also when the text leaves the hotel. |

When the database refuses a save of the count, the plugin tries it again every second. The log then has a warning of the plugin, at most one a minute. The emulator adds its own warning with the reason, such as `Plugin translator storage could not`. It writes the same failure at most once a minute, and another failure at once.

A saved count can be wrong, for example after a change by hand: a number below 0, or more characters of hotel texts than of all texts. The plugin then treats that month or day as used up, and the log has a warning that names it. A month or day with 2,305,843,009,213,693,951 characters or more is used up too, without a warning. Where a limit is set, however high, nothing new is translated until the month or day ends. To go on earlier, correct the row and restart the emulator.

The plugin remembers chat lines and their translations in memory, for as long as `cache_minutes` says. It never writes them to disk, and they are gone after a restart.

Only chat lines and hotel texts go to Microsoft. The plugin adds no names, ids or other data of players. Room names, mottos and group names are not hotel texts, so they do not go there.

## Update

1. Download the new `translator.dll` over the old one, and restart the emulator, as in [Install](#install) step 1.
2. Check with `:plugins list` in the hotel chat that the new version is `Active`.

An update does not change the settings in `server_settings`. The first start saved the defaults of that time there.

## Remove

1. Delete the plugin:
   - Linux: `sudo rm /var/www/hotel/emulator/plugins/translator.dll`
   - Windows: `Remove-Item C:\Hotel\emulator\plugins\translator.dll`
2. Restart the emulator: `sudo systemctl restart plusemu` on Linux, `Restart-Service PlusEMU` on Windows.
3. Delete the key from the database, because it stays there:

   ```sql
   DELETE FROM server_settings WHERE `key` = 'plugin.translator.azure_key';
   ```

The tables `plg_translator_*` stay in the database. Delete them when you do not use the plugin any more.

## Messages between the parts

| Name | Direction | Content |
|---|---|---|
| `translator.state` | server to client | The mode, the languages that the player can pick, the language of the player, whether the player wants translations of chat, the language of the hotel, whether the player picked a language before, and how many hotel texts the client can ask for in 60 seconds (0 means no limit). |
| `translator.pick` | client to server | The language that the player picked, and whether the player wants translations of chat. A language that is not offered changes nothing. |
| `translator.line` | server to client | The player who said the line, the room, the kind of the line (talk, shout or whisper), the line, the translation as plain text, and the language that Azure detected. The line is as the room saw it. For a player who hides a word of the line, it is as this player sees it, and the translation and the language are empty. The client then keeps the line as it is. |
| `translator.texts.ask` | client to server | The hashes of at most 300 hotel texts. A message with more, or with something that is not a hash, changes nothing. |
| `translator.texts` | server to client | The language of the hotel that the texts come from, the language of the translations, and for each hash the translation. An empty translation means that there is none, so the client does not ask again. |

The plugin does not answer a hash when it cannot translate the text now, for example at a limit, when too many texts wait, when a file or the catalogue failed and it does not know the text, when the catalogue page of the text closed in the meantime, or when the database refuses to give the saved translations. A message that is already on its way still arrives. When the database refuses, no text of the message goes to Azure, and the log has a warning, at most one a minute. Kept hashes (see below) are handled in groups of at most 300, and this rule then counts for each group: the texts of an earlier group can still go to Azure. The refused group and the later ones stay kept until the database works again. The client then asks again later.

While the plugin reads the files or the catalogue, it keeps the hashes that it does not know yet. It handles them in the order of the asks, within about a second after it has read the texts: a saved translation goes out at once, and a new text goes to Azure first. They count only once in `player_texts_per_minute`. When a player asks for texts in this time, the plugin first handles the kept hashes of all players whose texts it knows by then. So a text still counts for the first player who asked for it. A kept hash that is handled goes away, so each hash gets one answer. A hash that is then still not known gets an empty translation, or no answer when a file or the catalogue failed. The plugin keeps at most 10,000 hashes for all players together, and does not answer more than that. It drops the hashes of a player who logs out, and all hashes when hotel texts are turned off. It does not answer the hashes of a player who has another language at the end of the reading. When the player picks the first language again while the plugin still reads, the plugin handles them before any later ask.

No message to a client has the Azure key.

## Build and test from source

You need the .NET SDK 11.0.100 or a later patch. From the root of this repository:

```bash
dotnet test translator/server/tests
dotnet build translator/server/source -c Release
cp translator/server/source/bin/Release/net11.0/translator.dll translator/server/dist/
```

The build uses the plugin SDK and test packages in `packages/` of this repository (see `nuget.config`). The tests run the plugin in the fake hotel of `Plus.Plugin.Testing`, with a fake Azure on a local port. The DLL has `plugin.json` inside it, so you copy only the one file. The build also writes `source/messages.json`.
