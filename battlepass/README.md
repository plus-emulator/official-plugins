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

## Screenshots

The battle pass window in the standard look of Volt and in the themes. The player has reached the last tier of the season.

| Standard | Liquid glass light |
|---|---|
| ![Standard](screenshots/standard.png) | ![Liquid glass light](screenshots/glass-light.png) |
| **Liquid glass dark** | **Cyberpunk** |
| ![Liquid glass dark](screenshots/glass-dark.png) | ![Cyberpunk](screenshots/cyberpunk.png) |

## Where you type things

The guides use four places. This is what each one means:

| What you see in the guide | Where you type it |
|---|---|
| A command that starts with `sudo` | **Linux server:** a terminal on the server. From your own PC, log in with SSH, for example `ssh root@203.0.113.7` (use your server's address). |
| A PowerShell command | **Windows server:** PowerShell as Administrator. Open the Start menu, type `PowerShell`, right-click "Windows PowerShell" and choose "Run as administrator". |
| A command that starts with `:`, such as `:update settings` | **In the hotel:** log in to your hotel as a staff member, enter any room and type it in the chat bar. Other players do not see it. |
| SQL, such as `INSERT INTO ...` | **A database tool:** HeidiSQL on your PC, or `mariadb` on the server. The [installer README](https://github.com/plus-emulator/plusemu-installer#retrieve-passwords-and-connect-to-mariadb) shows how to connect. |

A hotel made with the PlusEMU installer runs the emulator as a background service. It has no console window where you can type. To load a new plugin there, you restart the emulator service. The guides show the command.

## Install

1. Install the [server part](server/README.md#install) in the emulator.
2. Install the [client part](client/README.md#install) in the client.
3. Players load the hotel page again. They find the battle pass button in the toolbar.

Each guide has the steps for a Linux server and for a Windows server. Both use the folders that the PlusEMU installer makes: `/var/www/hotel` on Linux and `C:\Hotel` on Windows.

At the first start, the plugin adds an example season of 30 days with 10 tiers, so you can try it at once. The [server README](server/README.md) explains how to make your own seasons, set the prices and give the gold pass.

## Themes

The battle pass looks good in the standard look of Volt and in the themes Liquid glass and Cyberpunk. A theme can give it its own colours with the `--battlepass-*` values. The Volt themes have their battle pass style in `battlepass.css`.
