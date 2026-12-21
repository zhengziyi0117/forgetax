# ForgeTax VFX Pack — Integration Guide

Self-contained under `Assets/_Project/Scripts/VFX/` + `Shaders/` + `Textures/VFX/`.  
Auto-boots via `ForgeVfxManager` (`RuntimeInitializeOnLoadMethod`) — no scene Missing Script risk.

**Enum note:** the repo uses `StrikeOutcome` (not `ForgeOutcome`):  
`Destroy | Damage | Maintain | Success | GreatSuccess | PendingShatter`.

## Wire into gameplay (3–5 one-liners)

Already hooked in this PR. If re-wiring after a gameplay refactor:

```csharp
// 1) Hammer strike outcome VFX
ForgeVfxManager.Instance.PlayHammerStrike(hitPos, res.Outcome, swordLevel);

// 2) Camera shake + flash feel (uses WorkshopCameraRig.TriggerShake)
ForgeVfxManager.Instance.PlayImpactFeel(res.Outcome);

// 3) Furnace preheat → heated blade glow/sparks
FindObjectOfType<SwordHeatVfx>()?.NotifyPreheated();

// 4) Tribute bell settlement
FindObjectOfType<TributeVfxController>()?.PlayBellStrike(bellResult);
```

Optional scene placement (auto-attached if missing):

```csharp
// 5) Ambient systems — or rely on ForgeVfxSceneHook auto-attach
stationFurnace.AddComponent<FurnaceVfxController>();
relicShelf.AddComponent<RelicAuraVfx>();
dragonStation.AddComponent<TributeVfxController>();
```

## Shaders (URP 14 / WebGL2)

| Shader | Purpose |
|--------|---------|
| `ForgeTax/VfxParticle` | Additive/alpha particles (`#pragma target 3.0`) |
| `ForgeTax/CoalGlow` | Furnace coal flicker (value-noise, no geom/compute) |

Textures: `Textures/VFX/{soft_glow,spark_streak,ember_smoke}.png` (+ `Resources/VFX/` copies for `Resources.Load`).

## Outcome visual language

| Outcome | Look |
|---------|------|
| Destroy | Crimson shatter sparks + dark smoke + red flash |
| Damage | Dull orange chips + light smoke + downward spray |
| Maintain | Warm green/amber ring + soft sparks |
| Success | Cyan-gold shower + rising motes + crisp ring |
| GreatSuccess | Purple-gold radial burst + dense fountain + bloom flash |
