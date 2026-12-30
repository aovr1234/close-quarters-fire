# Close Quarters Fire

**[Download Close Quarters Fire (ZIP)](https://github.com/aovr1234/close-quarters-fire/releases/latest/download/CloseQuartersFire-1.0.0.zip)** for RimWorld 1.7. Unzip it into the `Mods` folder; you also need Harmony (see Install).

A RimWorld 1.7 mod: colonists with guns shoot adjacent enemies instead of clubbing them.

## What changes

- Guns can be fired at an enemy on an adjacent tile, by colonists and by other humanlike pawns.
- Guns with a range over 27 (assault, bolt-action and sniper rifles) take 1.5 times as long to aim point-blank.
- Unchanged: launchers, grenades, miniguns and other weapons with bursts of 20 or more, flame and beam weapons.
- Ordered melee attacks still work.
- Settings: turn point-blank fire off for non-player pawns, or change the long gun aiming penalty.

## Install

1. Install [Harmony](https://github.com/pardeike/HarmonyRimWorld/releases/latest).
2. Copy this folder into RimWorld's `Mods` folder.
3. In the game's Mods menu, enable Harmony, then Close Quarters Fire, and restart.

## Build

Needs the .NET 10 SDK, the game, and Harmony installed in `Mods/HarmonyMod`.

```
dotnet build Source -c Release -p:RimWorldDir="C:\GOG Games\RimWorld"
```

## Credits

The idea follows earlier point-blank shooting mods for older RimWorld versions. This code was written from
scratch with AI assistance (Claude). It uses [Harmony](https://github.com/pardeike/Harmony) by Andreas Pardeike.
Not affiliated with Ludeon Studios.
