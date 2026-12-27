# ForgeTax Engineering, UI & Build Rules

## Protected Assets (Never Modify on Disk)
- **Never** edit `unity-project/Assets/_Project/Scenes/WorkshopMain.unity` on disk. Apply scene UI/lighting/collider improvements in runtime scripts.
- **Never** change existing `.meta` file GUIDs, `Models/Sword.obj`, or `Textures/VFX/`. Do not commit `preview-screenshots/` (gitignored local render output).
- **Never** delete `unity-project/Library/`.
- **Keep tracked URP assets**: Do not revert `unity-project/Assets/_Project/Settings/ForgeTax_URP_Renderer.asset` (+`.meta`) or `unity-project/Assets/_Project/Settings/UniversalRenderPipelineGlobalSettings.asset` (+`.meta`).
- Every new `.cs` file MUST be paired with a sibling `.cs.meta` containing a freshly generated unique 32-hex lowercase GUID.

## UI & UX Contracts
- Follow `.agents/skills/forgetax-game-ui-design/SKILL.md` for color tokens, typography, layout groups, and touch sizing.
- All stacked modal bodies must use `VerticalLayoutGroup` / `HorizontalLayoutGroup` + `LayoutElement`.
- Always check both `panel.transform.Find("ModalTitle")` and `cardBg.Find("ModalTitle")` when restyling legacy scene modals at runtime.
- Set `raycastTarget = false` on non-interactive text, dividers, and accent bars; `raycastTarget = true` on modal scrims.
- Use `ForgeFontProvider.GetFont()` and stretch anchors with `resizeTextForBestFit = true` on button labels.
- Keep world interactions diegetic 3D — do not add blocking popup pickers for relics.
- Route persistence through `ForgeTax.Platform.SaveService` instead of raw `PlayerPrefs` so WeChat MiniGame (`wx.setStorageSync`) and Android stay consistent.

## Dual-Platform & Release Rules
- Single source of truth: query `ForgeTax.Platform.PlatformFeatureFlags` (documented in `AGENTS.md` and `docs/platform_architecture.md`) — do not scatter ad-hoc `#if UNITY_WEBGL` / `#if WEIXINMINIGAME` checks in UI or gameplay scripts.
- **WeChat MiniGame (`WeChatLite`)**: Pure single-player ONLY — zero Co-op buttons/bridges (`SupportsCoopMultiplayer = false`), zero local host/LAN discovery, zero Android auto-updater UI or GitHub links (`SupportsAppAutoUpdate = false`), locked to `m_SupportsHDR: 0` (`ForgeTax_URP_Asset.asset`).
- **Android App (`AppHigh`)**: Full feature set — 2–4p Co-op, in-app Dual-Stack IPv6+IPv4 host & UDP `8788` LAN discovery, GitHub Releases auto-update, HDR/4xMSAA/Anisotropic graphics.
- Preserve in-game CADPA `8+` age-rating notice and `隐私保护指引` access on `MainMenuOverlay`, `MenuModal`, and `SettingsOverlay`.
- Always run before committing:
  1. `node test-engine.js` (must pass 9/9)
  2. Duplicate `.meta` GUID check (0 duplicates)
  3. Unity compile / URP sync (`ForgeTax.Editor.ForgeBuildTool.SyncUrpAssetsForRepoCli`)
- When building Android APKs, verify 16KB ELF `p_align = 0x4000` on all `lib/arm64-v8a/*.so`, valid `assets/bin/Data/level0`, and zero Missing Script or shader errors.
