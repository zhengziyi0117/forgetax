---
name: forgetax-game-ui-design
description: ForgeTax (铁匠造剑铺) 3D workshop mobile and WeChat MiniGame UI/UX design system, layout contracts, typography hierarchy, safe-area and WeChat capsule discipline, diegetic-first interaction rules, and modal/HUD verification checklist.
---

# ForgeTax Game UI/UX Design Skill

Use this skill whenever creating, modifying, or reviewing any runtime UI overlay, HUD element, modal dialog, button, or compliance badge in `unity-project/Assets/_Project/Scripts/UI/`.

## 1. Visual Theme & Color Tokens

All menus, modals, overlays, and buttons share the forged dark-iron, burnished-brass, crimson-accent, and parchment theme (matching `SettingsOverlay`, `SwordCodexOverlay`, and `RelicCodexOverlay`):

| Token | Hex | RGBA (`UnityEngine.Color`) | Usage |
|---|---|---|---|
| Dim scrim | `#080606` | `(0.03f, 0.025f, 0.022f, 0.78f–0.82f)` | Full-screen modal backdrop (`raycastTarget = true`) |
| Panel background | `#161311` | `(0.088f, 0.074f, 0.066f, 0.98f)` | Modal cards, dialog shells |
| Rail / Header bar | `#110E0D` | `(0.066f, 0.056f, 0.050f, 0.98f)` | Card headers, tab rails |
| Elevated card / Secondary fill | `#201B18` | `(0.125f, 0.106f, 0.094f, 0.95f)` | Secondary buttons, rows, chips |
| Burnished brass | `#C49A4A` | `(0.77f, 0.60f, 0.29f, 1f)` | Card outlines (`2, -2`), active borders, dividers |
| Ember highlight | `#E8B860` | `(0.91f, 0.72f, 0.38f, 1f)` | Primary CTA top bevel, version pills, update dots |
| Primary forge CTA | `#B87A28` | `(0.722f, 0.478f, 0.157f, 1f)` | Resume / confirm / primary actions |
| Primary CTA border | `#4A3014` | `(0.290f, 0.188f, 0.078f, 1f)` | Primary button outline (`2, -2`) |
| Crimson forge accent | `#B91C1C` | `(0.725f, 0.11f, 0.11f, 1f)` | `4px` top edge accent bar on modal cards |
| Danger muted crimson | `#421A17` | `(0.26f, 0.10f, 0.09f, 0.96f)` | Destructive secondary buttons (e.g., restart run) |
| Danger border | `#B3473D` | `(0.70f, 0.28f, 0.24f, 1f)` | Outline for destructive buttons |
| Parchment text | `#F5E8D6` | `(0.96f, 0.91f, 0.84f, 1f)` | Titles, primary labels, active body text |
| Muted subtitle | `#B3A38F` | `(0.70f, 0.64f, 0.56f, 1f)` | Status subtitles, hints, footer notes |
| CADPA 8+ emblem green | `#1E8449` | `(0.118f, 0.518f, 0.286f, 0.96f)` | Official `8+` age-rating badge fill (`#52BE80` border) |

## 2. Zero-Overlap Layout Laws

1. **Use Layout Groups for Stacked Modals**:
   - Every stacked menu or dialog body MUST use `VerticalLayoutGroup` / `HorizontalLayoutGroup` with `LayoutElement` (`preferredHeight` / `minHeight`).
   - Do **not** mix hardcoded anchored Y offsets across children with different parents.
2. **Serialized Scene Modal Re-parenting Rule**:
   - Legacy modals baked in `WorkshopMain.unity` (`MenuModal`, `ShatterRescueModal`, `BossModal`, `EndRunModal`) may have `ModalTitle` parented directly under the scrim backdrop instead of `ModalCardBg`.
   - Always look up **both** `cardBg.Find("ModalTitle")` and `panel.transform.Find("ModalTitle")`, and re-parent `ModalTitle` into the card header or card container before repositioning/styling.
   - **Never** modify `WorkshopMain.unity` on disk; apply visual upgrades cleanly at runtime.
3. **Scrollable Long Text**:
   - Any compliance copy, release notes, or multi-paragraph modal body MUST live inside `ScrollRect` + `RectMask2D` + `VerticalLayoutGroup` + `ContentSizeFitter` so it never clips on ultrawide or compact screens.
4. **Button Label Anchors & BestFit**:
   - Every button `Text` child MUST use stretch anchors (`anchorMin = Vector2.zero`, `anchorMax = Vector2.one`) with horizontal padding (`offsetMin = (10, 3)`, `offsetMax = (-10, -3)`).
   - Set `alignment = TextAnchor.MiddleCenter`, `horizontalOverflow = HorizontalWrapMode.Wrap`, `verticalOverflow = VerticalWrapMode.Truncate`, `resizeTextForBestFit = true`, `resizeTextMinSize = 12–14`, `resizeTextMaxSize = 18–24`.
   - Always assign fonts via `ForgeFontProvider.GetFont()`.

## 3. Mobile & WeChat Ergonomics

- **Touch targets**: Minimum height `46px` for modal/footer actions (`36px` acceptable only for secondary rail links inside large dialogs), `54px` for modal primary CTA, `66px` for HUD thumb-zone primary action.
- **Safe Area & WeChat Capsule Clearance**:
  - Keep HUD controls, corner badges, and compliance buttons clear of rounded screen edges, notches, and the WeChat MiniGame top-right capsule button.
  - Anchor bottom-right title-screen compliance controls at least `(-28, 24)` inside safe bounds.
- **Raycast Discipline**:
  - `raycastTarget = false` on ALL decorative `Image`s, `TopAccent` bars, brass dividers, icons, and ALL non-interactive `Text` labels.
  - `raycastTarget = true` on full-screen modal scrims so world taps/camera drags never leak behind an open dialog.

## 4. Diegetic-First & Zero-Popup Rule

- World interactions — relic vending machine, west wall relic shelf (including replacement), starter relic pedestals, sword rack, anvil, and dragon altar — MUST remain **diegetic 3D**.
- Never introduce blocking popup pickers for purchasing, inspecting, or replacing relics.
- When the player is holding a sword with no station targeted, merge floor-drop into the primary action button rather than spawning overlapping floating buttons.

## 5. Dual-Platform Compliance

- Gate Android self-updater UI, update dots, and GitHub release links strictly behind `AppUpdateManager.IsSupportedOnCurrentPlatform` (`false` on `UNITY_WEBGL || WEIXINMINIGAME`).
- Keep CADPA `8+` age-rating badge and `隐私保护指引` accessible on the Title Screen (`MainMenuOverlay`), Pause Menu (`MenuModal`), and Settings (`SettingsOverlay`).
- Persist all preferences (mute, sensitivity, FOV, codex discovery, tutorial flags) through `SaveService` instead of raw `PlayerPrefs`.

## 6. Pause Menu & Modal Verification Checklist

Before finishing any UI task, verify:
- [ ] Zero overlapping labels between title, subtitle, buttons, and footer links.
- [ ] Primary CTA (`继续锻造`) is visually dominant and highest-contrast inside the pause menu.
- [ ] Destructive actions (`重新开始本局`) are visually separated and require 2-tap confirmation.
- [ ] Android hardware Back / Escape closes overlays in priority order (`ComplianceOverlay` → `SwordCodex`/`RelicCodex` → `SettingsOverlay` → `RelicPanelOverlay` → `GhostModal` → `MainMenuOverlay` → `MenuModal`).
- [ ] `WorkshopMain.unity` remains untouched (`git diff` empty).
- [ ] `node test-engine.js` passes 9/9 and duplicate `.meta` GUID check passes with 0 duplicates.
