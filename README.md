<p align="center"><img src="docs/img/hero.jpg" width="100%" alt="HammerForge: the app icon and title next to the main menu and the forge screen"></p>

<p align="center">
  <a href="https://apps.apple.com/ca/app/id6845371894"><img src="https://img.shields.io/badge/Download%20on%20the-App%20Store-000000?style=for-the-badge&logo=apple&logoColor=white" height="50" alt="Download on the App Store"></a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Unity-6.3%20LTS-000000?logo=unity&logoColor=white" alt="Unity 6.3 LTS">
  <img src="https://img.shields.io/badge/C%23-game%20code-512BD4?logo=dotnet&logoColor=white" alt="C#">
  <img src="https://img.shields.io/badge/Objective--C%2B%2B-iOS%20plugins-000000?logo=apple&logoColor=white" alt="Objective-C++ iOS plugins">
  <img src="https://img.shields.io/badge/Game%20Center-leaderboards-34C759?logo=apple&logoColor=white" alt="Game Center leaderboards">
  <img src="https://img.shields.io/badge/AdMob-rewarded%20ads-EA4335?logo=googleadmob&logoColor=white" alt="AdMob rewarded ads">
  <img src="https://img.shields.io/badge/languages-5-c23a22" alt="Five languages">
</p>

**망치 한 방 대장간 HammerForge** ("one-strike forge") is a pixel-art iOS game about timing. Each wave starts at the anvil: tap in rhythm to forge your party's weapons, then watch four heroes fight it out, and tap again at the right moment to parry a boss.

I designed, programmed and published it on my own, from the first prototype to the App Store.

<table>
  <tr>
    <td align="center" width="25%"><h2>35</h2>weapons across<br>5 rarities</td>
    <td align="center" width="25%"><h2>5</h2>bosses, one every<br>5 waves</td>
    <td align="center" width="25%"><h2>15</h2>run perks</td>
    <td align="center" width="25%"><h2>5</h2>languages<br><sub>Korean, English, Japanese, Chinese (Traditional and Simplified)</sub></td>
  </tr>
</table>

## How it plays

<table>
  <tr>
    <td width="40%" align="center"><img src="docs/screenshots/forge.png" width="280" alt="The forge: a marker sweeps across four colored zones above the anvil"></td>
    <td>
      <p><b>Forge.</b> A marker sweeps across a gauge with one colored zone per hero. Tap to strike. The zone you hit decides whose weapon gets stronger, and the centre of a zone counts as a perfect. Five strikes make one weapon grade, from C up to SS.</p>
      <p><b>One more strike.</b> Some zones carry a "!". Hit one of those perfectly and you get an extra strike for that forge.</p>
      <p><b>Fight.</b> The party fights on its own. Bosses wind up a heavy slam first, and tapping during the wind-up parries it, stuns the boss and hits back for 2.5× damage.</p>
      <p><b>Build the run.</b> After every boss, pick 1 of 3 perks that last until the run ends.</p>
    </td>
  </tr>
</table>

## The party

Every hero has a job and equips their own class of weapon.

<p align="center"><img src="docs/img/party.png" width="80%" alt="The four heroes: warrior, archer, healer and support"></p>

| Hero | Role |
| --- | --- |
| Warrior | Front line. Heavy weapons cleave into the enemies behind. |
| Archer | Deals 1.4× damage to flying enemies. |
| Healer | Restores the party's shared HP and can cure poison. |
| Support | Raises shields, or swaps them for attack boosts. |

## Weapons and the forge shop

<p align="center"><img src="docs/img/weapons.png" width="100%" alt="All 35 weapons in a grid by hero, with frames colored by rarity"></p>

Weapons come from a gacha with the drop rates shown in the game. A **pity counter** guarantees a Legendary or better within 50 pulls. Duplicates add a star (up to five) instead of being wasted, gold raises each weapon up to +10, and wearing two or three weapons from the same set (Flame, Knights, Forest, Storm, Dragon) unlocks a set bonus. Some weapons change how a hero fights entirely: a staff that attacks instead of healing, a banner that roots every enemy, a bow whose arrows pierce the whole line.

## Bosses

<p align="center"><img src="docs/img/bosses.png" width="100%" alt="The five bosses: Slime King, Stone Golem, Fire Dokkaebi, Shadow Knight and Dragon"></p>

Each boss tests a different part of the party, and each one enters a rage below half HP and attacks faster.

## How it's built

### Everything in code

There are no hand-made prefabs or scene layouts. The UI, camera and scenes are all created from C# at runtime, so every change to the game lives in a diff that I can read and review.

### Timing a strike

On each tap the game finds the nearest zone and grades the hit by how close the marker is to that zone's centre:

```csharp
int tgt = 0; float d = 9;
for (int c = 0; c < 4; c++) { float dd = Mathf.Abs(cur - zc[c]); if (dd < d) { d = dd; tgt = c; } }
int q = d < zoneW * 0.25f ? 2 : d < zoneW / 2 ? 1 : 0;   // 2 perfect, 1 good, 0 miss
```

The marker speeds up with each strike and each wave, but its speed is capped so that late waves stay hard without becoming impossible. Upgrades and perks widen the zones or slow the marker.

### Gacha with pity

```csharp
s.pity++;
if (s.pity >= Pity) r = Random.value < 0.1f ? 4 : 3;      // 50th pull: Legendary, or Mythic 10% of the time
else { /* roll against the drop rates shown in the game */ }
if (r >= 3) s.pity = 0;
```

### Feel

Every strike combines a short freeze frame, screen shake, sparks and a haptic tap, and all of them get stronger for a perfect. Chaining perfects raises the pitch of each clang. On iOS, haptics go through a small Objective-C++ bridge to the Taptic Engine (`HFHaptics.mm`), and a second bridge (`HFAudio.mm`) sets the audio session so the game's sound behaves well alongside other apps.

### Five languages

The code keeps the original Korean strings, and `L.T()` looks each one up in a tab-separated table (`Assets/Resources/Loc/strings.txt`) with about 300 rows in five languages. The game follows the phone's language unless the player picks another one.

### Platform services

- **Game Center:** two leaderboards, for best wave and for total bosses defeated
- **AdMob:** rewarded ads only, never forced: revive once, double the gold from a run, or get a free gacha ticket
- **Tutorial:** an interactive first run that slows the marker and widens the zones

### Editor tooling

A one-click iOS build menu with the signing preset, a debug menu that jumps to boss waves or simulates perfect strikes and parries, a screenshot tool, and compile and runtime error logging.

## Project structure

| Path | Contents |
| --- | --- |
| [`Assets/Scripts/Game.cs`](Assets/Scripts/Game.cs) | Core loop, UI, forging and combat |
| [`Assets/Scripts/ForgeData.cs`](Assets/Scripts/ForgeData.cs) | Weapons, rarities, sets, upgrades, gacha and saves |
| [`Assets/Scripts/Perks.cs`](Assets/Scripts/Perks.cs) | The 15 run perks |
| `Assets/Scripts/` | Also `Gfx.cs` (pixel UI helpers), `Sfx.cs`, `Haptics.cs`, `Ads.cs`, `Rank.cs` (Game Center), `Loc.cs` |
| [`Assets/Plugins/iOS/`](Assets/Plugins/iOS) | Native haptics and audio bridges |
| [`Assets/Editor/`](Assets/Editor) | Importers and the build, debug and screenshot menus |
| `Assets/Resources/` | Sprites, audio, fonts and the translation table |
| [`docs/`](docs) | Support page and privacy policy for the App Store, plus images for this README |

## Build

1. Open the project with **Unity 6000.3.28f1** (Unity 6.3 LTS) with iOS Build Support installed.
2. Run **HammerForge → iOS Build** from the menu bar.
3. Open `Builds/iOS/Unity-iPhone.xcworkspace` in Xcode, choose your signing team, and run on a device. CocoaPods is required for the AdMob SDK.

## Credits and license

© 2026 Dogeon Nam. All rights reserved. The source is public so you can read it, but please don't republish the game, its art or its audio. All pixel art and audio were made for this project. The fonts keep their own licenses: [Galmuri](https://github.com/quiple/galmuri), Black Han Sans and Fusion Pixel, all under the SIL Open Font License (see `Assets/Resources/Fonts`).
