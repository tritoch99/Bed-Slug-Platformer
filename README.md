# Bed Slug

*A cozy tale of an orange tabby and his daily havoc.*

Bed Slug is a 2D pixel-art platformer made in Unity. You play an orange tabby cat with one goal each day: **find the cozy cat bed**. How tidy the house is when you get there is up to you. Knock vases off shelves, shred the curtains, TP the bathroom, ride the robot vacuum, and stack up **Mischief** points on your way to a nap.

![Title screen](Docs/screenshots/title.png)

## The concept

Each level is one "day" in the cat's life. You start somewhere in the house (or the yard, or the vet's) and have to work your way to the cat bed at the end. Along the way:

- **Collect fish treats** scattered around the level.
- **Cause mischief.** Swipe vases, mugs, books, flower pots and gnomes off ledges. Knock over trash cans, shred curtains, couches and toilet paper. Every bit of chaos earns Mischief points.
- **Avoid hazards** like water, cactus and thorn spikes, hot stove burners, sprinklers, the dog and the vet tech.
- **Use the environment.** Climb bookshelves, fences and trees. Ride robot vacuums and drones. Float up on ceiling-fan updrafts. Crawl under low furniture.
- **Eat at food bowls**, which act as checkpoints.
- You get **nine lives**, naturally.

## Story mode

| | |
|---|---|
| ![Day 1: The Living Room](Docs/screenshots/day1-start.png) | ![Living room curtains and table](Docs/screenshots/day1-living-room.png) |
| **Day 1: The Living Room**: stoves, shelves, curtains and a sleepy robot vacuum. | Knock things off the table and climb the curtains. |
| ![Day 2: The Backyard](Docs/screenshots/day2-backyard.png) | ![Day 3: Bedtime](Docs/screenshots/day3-bedtime.png) |
| **Day 2: The Backyard**: garden gnomes, sprinklers, a dog and drones you can ride. | **Day 3: Bedtime**: the house at night, with bookshelves to climb and cacti to dodge. |
| ![Day 4: The Vet Clinic](Docs/screenshots/day4-vet-clinic.png) | ![Day 5: The Big Vacuum](Docs/screenshots/day5-big-vacuum.png) |
| **Day 4: The Vet Clinic**: sneak past the vet techs and the barking caged dogs. | **Day 5: The Big Vacuum**: the boss fight. Hide behind the couch, knock things onto the vacuum, then claw it. |

## Level editor

The title screen also has a **Level Editor** and a **My Levels** list. Paint ground, walls, furniture, hazards, enemies and treats onto a grid. Pick a theme (Indoor, Outdoor, Night, Clinic), resize the map and play-test straight away.

![Level editor](Docs/screenshots/level-editor.png)

Custom levels are saved as plain `.txt` files in `Application.persistentDataPath/MyLevels`. They use the same character map as the built-in levels in [Levels.cs](Assets/BedSlug/Scripts/Levels.cs), so you can also write levels by hand. The full legend is at the top of that file.

## Controls

| Action | Keyboard | Gamepad |
|---|---|---|
| Move | A / D or ← / → | Left stick / D-pad |
| Jump | Space, Z, W / ↑ | South (A / ✕) |
| Run | Shift | Right trigger / shoulder |
| Swipe | X, J, Left Ctrl, or left-click | West (X / □) |
| Crouch / crawl | S / ↓ | Down |
| Pounce | Crouch, keep still, then Jump | |
| Climb | Push into shelves, fences, trees; Up on curtains | |
| Pause | Esc / P | Start |

## Running the project

1. Install **Unity 6000.6.0f1** (Unity 6) through Unity Hub.
2. Clone this repo and open the folder in Unity Hub.
3. Open `Assets/Scenes/SampleScene.unity` and press **Play**.

There are no art or audio assets to import. The sprites, tiles and sound effects are all generated in code at startup (see [Art.cs](Assets/BedSlug/Scripts/Art.cs), [PixelCanvas.cs](Assets/BedSlug/Scripts/PixelCanvas.cs) and [Sfx.cs](Assets/BedSlug/Scripts/Sfx.cs)). The game builds its own level, UI and camera when the scene loads ([GameManager.cs](Assets/BedSlug/Scripts/GameManager.cs)).

## Project layout

```
Assets/BedSlug/Scripts/
  GameManager.cs      run state, HUD, menus, title screen
  CatController.cs    movement, climbing, pouncing, swiping
  Levels.cs           the five story levels as character maps
  LevelBuilder.cs     turns a level map into tilemaps and props
  LevelEditor.cs      in-game level editor
  LevelFiles.cs       saving / loading custom levels
  Enemies.cs          dog, vet tech, vacuums, drones, the boss
  Props.cs, PropsExtra.cs   knockable and shreddable objects
  Art.cs, ArtExtra.cs, CatFrames.cs   procedural pixel art
  Sfx.cs              procedural sound effects and ambience
```
