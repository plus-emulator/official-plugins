# Stress test

Fills a room with players and bots that have no account, so you see how the room and the hotel run with many avatars. Players walk around and talk. Bots walk around by themselves. Heavy players ride horses on a roller.

- `:stress players 500` brings 500 players in at the door. They walk to a new tile every few seconds and talk now and then.
- `:stress players 200 heavy` puts 200 players on horses on the roller under you, or on the first roller of the room.
- `:stress bots 300` brings 300 bots in at the door.
- `:stress players clear` and `:stress bots clear` remove them again.

The avatars are never saved. They leave when you leave the room, when the room unloads, and when the plugin stops.

The stress test has only a server part.

| Part | Runs in | Version | Install guide |
|---|---|---|---|
| Server part | the PlusEMU emulator | 1.0.0 | [server/README.md](server/README.md) |

## Screenshots

300 roaming players and 100 bots:

![A room full of stress players who walk and talk](screenshots/crowd.png)

Heavy players ride horses on a roller:

![Stress players on horses on a roller](screenshots/heavy.png)

## Where you type things

The guides use four places. This is what each one means:

| What you see in the guide | Where you type it |
|---|---|
| A command that starts with `sudo` | **Linux server:** a terminal on the server. From your own PC, log in with SSH, for example `ssh root@203.0.113.7` (use your server's address). |
| A PowerShell command | **Windows server:** PowerShell as Administrator. Open the Start menu, type `PowerShell`, right-click "Windows PowerShell" and choose "Run as administrator". |
| A command that starts with `:`, such as `:plugins list` | **In the hotel:** log in to your hotel as a staff member, enter any room and type it in the chat bar. Other players do not see it. |
| SQL, such as `INSERT ...` | **A database tool:** HeidiSQL on your PC, or `mariadb` on the server. The [installer README](https://github.com/plus-emulator/plusemu-installer#retrieve-passwords-and-connect-to-mariadb) shows how to connect. |

A hotel made with the PlusEMU installer runs the emulator as a background service. It has no console window where you can type. To load a new plugin there, you restart the emulator service. The guides show the command.

## Install

Install the [server part](server/README.md#install) in the emulator. Then type `:stress players 50` in one of your rooms.
