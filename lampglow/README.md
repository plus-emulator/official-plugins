# Lamp glow

Lamps light the room around them. The light falls on the floor, the walls, the furni and the avatars, and things that stand in the way give a soft shadow.

- The plugin adds the furni interactions `lampglow_lamp` and `lampglow_lamp_reversed`. You choose which furni are lamps.
- A lamp shines when it is on. Players switch it like any other furni.
- The colour comes from the picture of the lamp, so a red lantern gives red light. The light of several lamps mixes.
- The light gets weaker further away from the lamp. The rest of the room gets darker while a lamp is on.
- The mood light of the room keeps its colour, and the lamps shine through it.
- Each player can turn the light off in the settings.
- Photos show the light too.

Lamp glow has two parts. You need both.

| Part | Runs in | Version | Install guide |
|---|---|---|---|
| Server part | the PlusEMU emulator | 1.2.0 | [server/README.md](server/README.md) |
| Client part | the Volt client | 1.2.0 | [client/README.md](client/README.md) |

What must match is the message version: both parts say `"messages": 2`. When you update from 1.0.0, replace both parts.

The light in photos needs both parts from 1.2.0, a version of PlusEMU and its camera service after v1.22.0, and a version of Volt after v1.15.0. With an older version, photos show the room without the light.

## Screenshots

| Lamps off | Lamps on |
|---|---|
| ![A room with three lamps that are off](screenshots/lamps-off.png) | ![The same room with the lamps on](screenshots/lamps-on.png) |
| **Mood light, lamps off** | **Mood light, lamps on** |
| ![A dark blue room with the lamps off](screenshots/night-lamps-off.png) | ![The dark blue room with the lamps on](screenshots/night-lamps-on.png) |

## Install

1. Install the [server part](server/README.md#install) in the emulator.
2. Install the [client part](client/README.md#install) in the client.
3. [Choose which furni are lamps](server/README.md#choose-the-lamps).

## Limits

- Only floor furni can be lamps. Wall furni do take light.
- At most 8 lamps shine in one room at the same time. At most 32 things give a shadow, the ones closest to the lamps.
- A photo always shows the light, also when the player who takes it turned the light off.
- The light shows only in Volt.
