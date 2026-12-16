<p align="center"><img src="Assets/Icon/AppIcon.png" width="128" alt="HammerForge icon"></p>

# HammerForge (망치 한 방 대장간)

A pixel-art iOS mobile game built in Unity: time your hammer strikes to forge weapons, then send a four-hero party into auto-battles against waves of monsters and bosses.

> 망치 타이밍으로 무기를 단조하고, 4인 파티로 몬스터 웨이브와 보스를 상대하는 픽셀아트 모바일 게임 (Unity, iOS).

<p align="center">
  <img src="Docs/screenshots/menu.png" width="260" alt="Main menu">
  &nbsp;&nbsp;
  <img src="Docs/screenshots/forge.png" width="260" alt="Forging a weapon mid-wave">
</p>

## Gameplay

- **Forging:** a marker sweeps across a gauge split into colored zones, one per hero. Tap on time to strike; the zone you hit decides which hero's weapon gets the enhancement, and perfect hits are worth more. Chaining perfects raises the pitch of each strike.
- **Party of four:** warrior (front line, parries boss slams), archer (targets flying enemies), healer (restores shared HP), and support (shields). Each hero equips their own weapon class.
- **Waves and bosses:** four monster types with distinct behavior (fast bats, tanky skeletons, poison mushrooms) and a boss every 5 waves. Bosses telegraph heavy attacks that you tap to parry.
- **Run perks:** after bosses, pick 1 of 3 perks (15 total) that last for the run, so each run builds differently.
- **Gacha and collection:** weapons across five rarities with displayed drop rates and a pity system. Duplicates add permanent stars.
- **Meta progression:** gold upgrades, weapon collection bonuses, and saved progress.

## Tech highlights

- **Code-built UI and scenes:** the whole game (UI, camera, scenes) is generated from C# at runtime, with no hand-edited prefabs, so every change lives in code.
- **Pixel-art pipeline:** custom editor importers set point filtering and borders for sprites, plus the Galmuri pixel font.
- **Procedural 8-bit audio:** all sound effects and three looping music tracks were synthesized, so there are no licensing concerns.
- **Native iOS plugins:** Objective-C++ bridges for Taptic Engine haptics (`HFHaptics.mm`) and audio session handling (`HFAudio.mm`).
- **Platform services:** Game Center leaderboards, Google AdMob rewarded ads (revive, 2x gold, gacha ticket), and an interactive first-run tutorial.
- **Editor tooling:** a one-click iOS build menu with signing preset, a debug menu to jump to boss waves and simulate perfect strikes, and compile and runtime error logging.

## Project layout

```
Assets/
  Scripts/      Game.cs (core loop, UI, combat), ForgeData.cs (weapons, rarities, formulas),
                Perks.cs, Gfx.cs, Sfx.cs, Haptics.cs, Ads.cs, Rank.cs
  Editor/       Setup importers, build and debug menus
  Plugins/iOS/  Native haptics and audio bridges
  Resources/    Sprites, audio, fonts
```

## Build

1. Open the project with **Unity 6000.3.28f1** (Unity 6.3 LTS) with iOS Build Support installed.
2. Run **HammerForge → iOS Build** from the menu bar.
3. Open `Builds/iOS/Unity-iPhone.xcworkspace` in Xcode, choose your signing team, and run on a device. CocoaPods is required for the AdMob SDK.

## Credits

- Fonts: [Galmuri](https://github.com/quiple/galmuri) and Black Han Sans, both under the SIL Open Font License (see `Assets/Resources/Fonts`).
- All pixel art and audio were created for this project.
