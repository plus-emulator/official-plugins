# HabboRetros votes

Players vote for the hotel on [HabboRetros](https://habboretros.com) from inside the hotel, and get a reward for each vote. The hotel checks every vote with HabboRetros before it pays.

- A vote window opens at login, or once a day. It shows the rewards of today in large pictures and the streak of the player.
- "Vote now" opens the HabboRetros vote page in the window, or in a new browser tab. After the vote, HabboRetros sends the player back, and the reward shows in the hotel at once.
- A vote icon in the toolbar shows while the player can vote. It goes away after the vote and comes back when the player can vote again. A bubble tells the player too.
- "Maybe later" closes the window. "Don't remind me this session" also hides the icon and the reminders until the player opens the hotel again.
- Rewards for every vote: credits, duckets, diamonds or any other currency, furni, a badge or an effect.
- Streak bonuses: extra rewards on a day of the streak, such as day 7, once or again every 7 days. A vote within 48 hours of the last vote keeps the streak. The owner sets this time from 30 to 72 hours.
- The owner sets it all up in the hotel, in a setup window: the connection to HabboRetros, the popup, the rewards and a preview.
- Each vote pays once. HabboRetros counts one vote per internet connection per day. When two accounts share a connection, only the account that voted gets the reward, and the other account sees why.

The plugin has two parts. You need both.

| Part | Runs in | Version | Install guide |
|---|---|---|---|
| Server part | the PlusEMU emulator | 1.1.0 | [server/README.md](server/README.md) |
| Client part | the Volt client | 1.1.0 | [client/README.md](client/README.md) |

What must match is the message version: both parts say `"messages": 1`.

## Screenshots

The vote window, the reward after a vote and the setup window, in the standard look of Volt and in the themes.

| Standard | Liquid glass light |
|---|---|
| ![Standard](screenshots/air.png) | ![Liquid glass light](screenshots/glass-light.png) |
| **Liquid glass dark** | **Cyberpunk** |
| ![Liquid glass dark](screenshots/glass-dark.png) | ![Cyberpunk](screenshots/cyberpunk.png) |

## Where you type things

The guides use four places. This is what each one means:

| What you see in the guide | Where you type it |
|---|---|
| A command that starts with `sudo` | **Linux server:** a terminal on the server. From your own PC, log in with SSH, for example `ssh root@203.0.113.7` (use your server's address). |
| A PowerShell command | **Windows server:** PowerShell as Administrator. Open the Start menu, type `PowerShell`, right-click "Windows PowerShell" and choose "Run as administrator". |
| A command that starts with `:`, such as `:habboretros setup` | **In the hotel:** log in to your hotel as a staff member, enter any room and type it in the chat bar. Other players do not see it. |
| SQL, such as `INSERT ...` | **A database tool:** HeidiSQL on your PC, or `mariadb` on the server. The [installer README](https://github.com/plus-emulator/plusemu-installer#retrieve-passwords-and-connect-to-mariadb) shows how to connect. |

## Install

1. Install the [server part](server/README.md#install) in the emulator.
2. Install the [client part](client/README.md#install) in the client.
3. Give your rank the setup key: see [Who may set it up](server/README.md#who-may-set-it-up).
4. Connect the hotel to HabboRetros: see [Connect to HabboRetros](#connect-to-habboretros).

## Do not use it with the HabboRetros check of Atom CMS

Atom CMS can also ask players to vote before they enter the hotel. **Do not use that website check with HabboRetros together with this plugin**, because players then get no reward:

- A vote on the website does not tell HabboRetros which player voted. It uses up the player's vote of the day, so the plugin cannot pay a reward for it.
- HabboRetros has one Return URL for each server. The website check needs the address of your hotel there, and this plugin needs the address of `return.html`.

Do one of these in Atom CMS:

- **Turn the website check off:** set `VOTE_SITE_ENABLED=false` in the `.env` file.
- **Keep the website check, but use FindRetros for it:** set the website setting `vote_site` to `findretros`, and set `VOTE_SITE_NAME` in the `.env` file to the name of your hotel on FindRetros.

After a change in `.env`, run `php artisan config:cache` in the folder of Atom CMS. For the Rust version of Atom CMS, restart it instead.

## Connect to HabboRetros

You need a HabboRetros account with your hotel listed on it. When you use Atom CMS, first read [Do not use it with the HabboRetros check of Atom CMS](#do-not-use-it-with-the-habboretros-check-of-atom-cms).

1. On HabboRetros, open the API page of your server in "My servers". Make an API key (it starts with `hrk_`), turn on player signing and copy the signing secret (it starts with `hrus_`).
2. In the hotel, type `:habboretros setup`. The setup window opens.
3. On the tab "Connection", fill in:
   - **Server slug:** the name of your hotel in its HabboRetros address. For `habboretros.com/servers/my-hotel` it is `my-hotel`.
   - **API key** and **Signing secret:** the two values from step 1.
4. Press "Test connection". It shows the name of your hotel, its rank and the votes of today. While HabboRetros reviews your hotel, it says so: votes and rewards already work then. When the key belongs to another server slug, it says so. It saves nothing.
5. Copy the **Return URL** with "Copy", and paste it as Return URL on the HabboRetros API page. It looks like `https://your-hotel.com/client/plugins/habboretros/return.html`. HabboRetros sends players back to this page after they vote.
6. Set the rewards on the tab "Rewards", and press "Save".
7. Send a test vote: see [Test the rewards](#test-the-rewards).

When you choose "New secret" on HabboRetros, the old signing secret stops at once. Put the new secret in the setup window straight away, or votes give no reward.

After saving, the window shows the key and the secret only as `hrk_••••` and the last 4 characters. Nobody can read them back in the hotel, also not the owner. Leave the field empty to keep the saved value.

The plugin starts with example rewards: 100 credits and 25 duckets for every vote, and 5 diamonds every 7 days of the streak.

## Test the rewards

HabboRetros can send a test vote, so you see the rewards without a real vote.

1. In the hotel, type `:habboretros setup` and keep the window open. Below "Test connection" it shows your player ID. Press "Copy".
2. In another tab of the same browser, open your server's API page on HabboRetros and choose "Send a test vote".
3. Paste your player ID as the player, and send it.
4. Go back to the hotel. The window shows "The test vote works!" and you get the rewards of every vote.

A test vote pays real rewards, but only to a rank that may open the setup window. It does not change the streak or the next vote time, and it gives no streak bonus. It does not check your signing secret: for that, make one real vote.

## Show your online count on HabboRetros

HabboRetros can show how many players are online in your hotel. It reads the number from a link every 5 minutes. The link gives only the number, never who is online.

1. In the hotel, type `:habboretros setup`. At the bottom of the tab "Connection" you find the **Online count link**, such as `https://your-hotel.com/api/online-count`. The window says whether the link works.
2. When it works, press "Copy". When it does not work yet, first do [Make the link work without Atom CMS](#make-the-link-work-without-atom-cms).
3. On HabboRetros, open the API page of your server, paste the link under "Online count" and choose "Test". When HabboRetros asks which number is the count, pick it.

The link must start with `https://` and must not redirect to another address.

### Make the link work without Atom CMS

Atom CMS (PHP and Rust) already has this link, so you can skip this part. For another website you need a PlusEMU version that has the online count, and one rule in your web server that sends the link to the emulator. The emulator listens on `127.0.0.1:8080`: see `WebServer` in its `Config/config.json`.

**Do not open port 8080 to the internet.** The rule makes only this one address public.

**nginx:** put this inside the `server` block of your hotel, then run `sudo nginx -t && sudo systemctl reload nginx`:

```nginx
location = /api/online-count {
    proxy_pass http://127.0.0.1:8080;
    proxy_set_header X-Real-IP $remote_addr;
}
```

**Apache:** put this inside the `VirtualHost` of your hotel. Turn on the modules with `sudo a2enmod proxy proxy_http headers`, then run `sudo systemctl restart apache2`:

```apache
<Location "/api/online-count">
    ProxyPass "http://127.0.0.1:8080/api/online-count"
    RequestHeader set X-Real-IP "expr=%{REMOTE_ADDR}"
</Location>
```

**IIS:** install [URL Rewrite](https://www.iis.net/downloads/microsoft/url-rewrite) and [Application Request Routing](https://www.iis.net/downloads/microsoft/application-request-routing), and turn on the proxy in Application Request Routing. In URL Rewrite of your site, open "View Server Variables" and add `HTTP_X_REAL_IP`: without it, IIS answers with error 500. Put this rule first in the `rules` of the `web.config` of your hotel:

```xml
<rule name="Online count" stopProcessing="true">
  <match url="^api/online-count$" />
  <serverVariables>
    <set name="HTTP_X_REAL_IP" value="{REMOTE_ADDR}" />
  </serverVariables>
  <action type="Rewrite" url="http://127.0.0.1:8080/api/online-count" />
</rule>
```

Keep the line with `X-Real-IP` or `HTTP_X_REAL_IP`. It tells the emulator who asks, so one visitor cannot use up the limit of the others.

Then open the link in your browser. It shows `{"online":12}`.

The emulator protects the link: it counts the players at most once in 10 seconds, and each internet address may ask 30 times a minute. After that it answers "Too many requests" (HTTP 429). HabboRetros asks far less often.

## How players vote

1. The vote window opens a few seconds after login, or the player clicks the vote icon in the toolbar, or types `:habboretros`.
2. "Vote now" opens the vote page of HabboRetros. The player votes there.
3. HabboRetros sends the player back. The window shows "Checking your vote with HabboRetros...", and then the rewards and the streak day.
4. The next vote is possible when HabboRetros allows it, mostly 24 hours later. The window shows the time until then.

When HabboRetros has not counted a vote, or did not count it, the player sees "Vote not counted yet" or "Vote not counted" and gets nothing. When HabboRetros cannot be reached, "Try again" checks the same vote again. When the player voted but the reward did not arrive, for example because the vote page was closed too early, the hotel pays it when the player logs in again within 24 hours, and tells the player with a bubble. A reward that the hotel could not give is paid at the next login.

## Themes

The window takes the look of the theme: the standard look of Volt, Liquid glass (light and dark) and Cyberpunk each have their own style. A theme of your own can change it with the `--habboretros-*` values that [client/README.md](client/README.md#themes) lists.
