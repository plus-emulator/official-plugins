# Battle pass

A battle pass for your hotel. A season has a line of tiers and two reward tracks:

- **Free track:** every player gets these rewards.
- **Gold track:** only players with the gold pass of the season get these rewards.

Players earn points (XP) by chatting, spending time in rooms, unlocking achievements and scoring in games. With enough points they reach the next tier and claim its rewards: credits, duckets, diamonds, furni or badges. Players can buy the gold pass and buy a tier in the client. Staff and your website can give the gold pass too.

The battle pass has two parts. You need both.

| Part | Runs in | Version | Install guide |
|---|---|---|---|
| Server part | the PlusEMU emulator | 2.2.0 | [server/README.md](server/README.md) |
| Client part | the Volt client | 2.0.0 | [client/README.md](client/README.md) |

The two parts have different version numbers, but they work together. What must match is the message version: both parts say `"messages": 2`.

## Install in 5 steps

The paths are those of a hotel made with the PlusEMU installer on Linux (`/var/www/hotel`). On Windows the hotel is in `C:\Hotel`.

1. Copy `server/dist/battlepass.dll` into `/var/www/hotel/emulator/plugins/`.
2. Type `plugins reload` in the server console of the emulator, or restart the emulator with `sudo systemctl restart plusemu`.
3. Copy the folder `client/dist/battlepass` into `/var/www/hotel/client/plugins/`.
4. Add `"battlepass"` to `plugins.enabled` in `/var/www/hotel/client/configuration/ui-config.json`.
5. Players load the hotel page again. They find the battle pass in the toolbar.

At the first start, the plugin adds an example season of 30 days with 10 tiers, so you can try it at once. The [server README](server/README.md) explains how to make your own seasons, set the prices and give the gold pass.

## Themes

The battle pass looks good in the standard look of Volt and in the themes Liquid glass and Cyberpunk. A theme can give it its own colours with the `--battlepass-*` values. The Volt themes have their battle pass style in `battlepass.css`.
