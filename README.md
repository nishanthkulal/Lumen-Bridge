# Lumen Bridge

A cozy mobile light-puzzle game. **Light is solid.** Nell sleepwalks forward on her own, and you aim lamps and mirrors so their beams become the bridges, ramps and stairs that carry her safely back to bed.

10 handcrafted levels across three worlds (Bedroom, Rooftops, Dream Sky), built in Unity 6 for Android and iOS (landscape).

---

## How to play

### The goal
Get Nell to her **bed**. She can't be steered: once she starts dreaming she walks straight ahead, climbs gentle slopes, turns around when she bumps into a wall, and falls if there is nothing under her feet. If she falls, she wakes up and you try again.

### Each level has two phases

1. **Plan** – Nell is asleep at the start. Rotate the lamps and mirrors to build a path of light. Take your time; nothing moves yet.
2. **Dream** – Tap the **Dream (play)** button. Nell starts walking along whatever light you've built.

You can keep rotating lamps **while she walks**. Some levels need it: in *Night Shift* you have to move a lamp mid-walk.

### Controls

| Action | How |
|---|---|
| Rotate a lamp or mirror | Touch inside its dotted ring and drag around it |
| Start the walk | **Dream** button (bottom corner) |
| Stop and go back to planning | **Rewind** button (same spot while walking). Your angles are kept |
| Get help | **Hint** button (top corner). Shows the right angle for one piece; 3 per level |
| Pause, restart, settings, map | **Pause** button |

In the editor the mouse works the same as a finger.

**Angle snap** (on by default) rotates in 5° steps, which makes solutions easy to hit. Turn it off in Settings for free rotation.

### Beams

- A beam is a **one-way floor**: Nell can stand and walk on top of it, and light never pushes her from below.
- Beams that are too steep can't be climbed. Keep ramps fairly gentle.
- Beams stop at walls, blocks, clouds and closed doors.

### Pieces you'll meet

| Piece | What it does |
|---|---|
| **Lamp (gold base, dotted ring)** | Rotatable light source. |
| **Fixed lamp (grey base, padlock)** | Always on, can't be rotated. Its beam is part of the level, so build around it. |
| **Mirror** | Reflects a beam. Some can be rotated, some are fixed. |
| **Prism** | Splits a white beam into three coloured beams (Ember, Leaf, Sky) fanning out at different angles. |
| **Colour filter** | Turns any beam passing through it into its colour. |
| **Colour glass** | Only lets a beam of its own colour through; blocks every other colour. |
| **Crystal sensor + Dream door** | Light the crystal with a beam of its colour (match the shape icon) and its linked door opens. |
| **Drifting cloud** | Moves along a path and blocks light while it passes. Timing matters. |
| **Dream stars** | Optional collectibles along the way. Up to 3 per level. |

Every colour also has a shape, so you never have to rely on colour alone: **Ember = triangle**, **Leaf = circle**, **Sky = square**.

### Stars and progress
- Reaching the bed completes the level and unlocks the next one on the level map.
- Each level has 3 stars to collect on the way. Your best result is saved.
- Collect all **30 stars** to unlock the golden lamp skin.
- Progress and settings save automatically.

### Settings
Music, Sound effects, Haptics, Angle snap, **Left-handed** layout (mirrors the HUD), Battery saver (lower frame rate) and Reduce motion.

### Stuck?
- **Rewind** keeps your angles, so you can make small adjustments and try again.
- **Restart** (in the Pause menu) resets every piece to its starting angle.
- Use a **Hint**: a ghost beam shows where one piece should point.
- If Nell paces back and forth forever, your path has a dead end. Rewind and change an angle.

---

## Levels

| # | Name | World | New idea |
|---|---|---|---|
| 1 | First Light | Bedroom | One lamp, one bridge |
| 2 | Uphill Dreams | Bedroom | Ramps and two lamps |
| 3 | Turn Around | Bedroom | Walls turn Nell back; fixed lamp |
| 4 | Mirror, Mirror | Rooftops | Mirrors |
| 5 | Night Shift | Rooftops | Move a lamp while she walks |
| 6 | Split Dreams | Rooftops | Prism |
| 7 | Colour Glass | Rooftops | Filters and colour glass |
| 8 | Crystal Door | Dream Sky | Sensors open doors |
| 9 | Drifting Cloud | Dream Sky | Moving clouds block light |
| 10 | The Long Night | Dream Sky | Everything together |

---

## Running the project

**Requirements:** Unity **6000.3.10f1** (Unity 6.3 LTS) with Android and/or iOS build support.

1. Clone the repository and open the folder in Unity Hub.
2. Open `Assets/_LumenBridge/Scenes/Core.unity` and press **Play**. Core is the persistent scene; it loads the Title screen, level map and levels on its own.
3. To build for mobile: **File → Build Profiles**, switch to **Android** (or iOS), and build. The project is set up for IL2CPP ARM64, ASTC textures, landscape orientation and an Android App Bundle (`.aab`).

### Project layout

```
Assets/_LumenBridge/
  Scenes/          Core, Title, LevelMap, Levels/L01–L10
  Scripts/
    Light/         Beam tracing, mesh and colliders, optics (lamp, mirror, prism, filters, sensors, doors, clouds)
    Sleepwalker/   Nell's motor and visuals
    Level/         Game state machine, level session, level data
    UI/            Title, level map, HUD, menus
    Input/         Touch input
    Platform/      Frame rate, quality tiers, haptics, app lifecycle
    Save/          Progress and settings (JSON)
    Editor/        Project and level builder
  Data/Levels/     Level definitions (name, world, music, hint solutions)
  Tests/           Edit Mode and Play Mode tests, including a solution test for every level
```

### Tests
Open **Window → General → Test Runner** and run all tests. The Play Mode suite plays every level with its stored hint solution and checks that Nell reaches the bed.
