using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ForgeTax.Core;
using ForgeTax.Workshop;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace ForgeTax.Editor
{
    public static class StarterRelicBoardGlyphProbe
    {
        private static readonly HashSet<char> ForbiddenGlyphs = new HashSet<char>
        {
            '\u25A1', // □
            '\u25A0', // ■
            '\u25A2', // ▢
            '\u25AA', // ▪
            '\u25AB', // ▫
            '\u26A0', // ⚠
            '\u2728', // ✨
            '\u2726', // ✦
            '\u25C6', // ◆
            '\u2605', // ★
            '\u25B6', // ▶
            '\u25C0', // ◀
            '\u25B2', // ▲
            '\u25BC', // ▼
            '\u2630', // ☰
        };

        private static string GetArg(string flag, string fallback)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            return fallback;
        }

        private static void SetupSceneWithLots(out ForgeGameController ctrl, out StarterRelicTableStation station, bool populateDemoLots)
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/WorkshopMain.unity", OpenSceneMode.Single);
            ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>();
            var engine = new ForgeEngine();
            engine.StartNewRun();
            if (populateDemoLots)
            {
                // Equip relics so all 3 lot symbol types appear on the board (base □, removed ×, added +):
                // iron_hoop removes 2 破坏 base tickets -> 7 base + 2 removed ×
                // bent_nail adds 4 成功 tickets -> 11 base + 4 added +
                // golden_nail adds 2 大成功 tickets -> 2 base + 2 added +
                // OssuaryTicketDamage adds 6 损伤 tickets -> 3 base + 6 added +
                engine.State.Relics.Add("iron_hoop");
                engine.State.Relics.Add("bent_nail");
                engine.State.Relics.Add("golden_nail");
                engine.State.OssuaryTicketDamage = 6;
            }
            ctrl.InitializeForProbe(engine);
            station = ctrl.starterRelicTable != null
                ? ctrl.starterRelicTable
                : UnityEngine.Object.FindObjectOfType<StarterRelicTableStation>();
            if (station != null)
            {
                station.Refresh(engine);
                station.UpdateLotteryChart(engine);
            }
            Canvas.ForceUpdateCanvases();
        }

        public static void CaptureScreenshots()
        {
            string outDir = GetArg("-shotOut", Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs", "relic_glyph_shots"));
            string prefix = GetArg("-shotPrefix", "board");
            Directory.CreateDirectory(outDir);

            SetupSceneWithLots(out _, out var station, populateDemoLots: true);
            Transform lots = station != null ? station.transform.Find("DrawLotsChart_Canvas") : null;
            if (lots == null)
                throw new Exception("DrawLotsChart_Canvas not found under StarterRelicTableStation");

            // Hide any screen-space HUD overlays so the 3D wall board is completely unobstructed
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Canvas>())
            {
                if (c.renderMode != RenderMode.WorldSpace)
                    c.enabled = false;
            }

            // Camera directly facing the west-wall DrawLotsChart_Canvas
            // DrawLotsChart_Canvas faces +X (east, into the workshop); place camera at +X looking toward the board
            Vector3 boardCenter = lots.position;
            Vector3 boardForward = lots.forward; // canvas normal
            // Pick the side of the board that faces toward the room center (x=0, z=0)
            Vector3 toRoom = new Vector3(0f, boardCenter.y, boardCenter.z) - boardCenter;
            Vector3 camDir = Vector3.Dot(boardForward, toRoom) >= 0f ? boardForward.normalized : -boardForward.normalized;
            // Frame the 抽签表 + upper relic shelf (matching ref_04_relic.jpg framing)
            Vector3 lookTarget = boardCenter + new Vector3(0f, -0.22f, 0f);
            Vector3 camPos = lookTarget + camDir * 1.95f + new Vector3(0f, 0.05f, 0f);

            GameObject camGo = new GameObject("RelicGlyphShotCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.05f, 0.04f, 1f);
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 40f;
            cam.transform.position = camPos;
            cam.transform.LookAt(lookTarget, Vector3.up);

            RenderToPng(cam, 1600, 720, Path.Combine(outDir, $"{prefix}_20x9_1600x720.png"));
            RenderToPng(cam, 1560, 720, Path.Combine(outDir, $"{prefix}_195x9_1560x720.png"));

            // Tight close-up of the 抽签表 itself so every lot icon is crystal-clear
            cam.fieldOfView = 30f;
            cam.transform.position = boardCenter + camDir * 1.55f;
            cam.transform.LookAt(boardCenter, Vector3.up);
            RenderToPng(cam, 1600, 720, Path.Combine(outDir, $"{prefix}_closeup_1600x720.png"));

            UnityEngine.Object.DestroyImmediate(camGo);
            Debug.Log($"[StarterRelicBoardGlyphProbe] Captured screenshots with prefix={prefix} in {outDir}");
        }

        private static void RenderToPng(Camera cam, int w, int h, string path)
        {
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        public static (int passed, int failed, List<string> lines) RunChecks(StarterRelicTableStation existingStation = null, ForgeEngine existingEngine = null)
        {
            int passed = 0, failed = 0;
            var lines = new List<string>();
            void Check(bool ok, string msg)
            {
                if (ok) { passed++; lines.Add($"[PASS] {msg}"); }
                else { failed++; lines.Add($"[FAIL] {msg}"); }
            }

            StarterRelicTableStation station = existingStation;
            ForgeEngine engine = existingEngine;
            if (station == null || engine == null)
            {
                SetupSceneWithLots(out var ctrl, out station, populateDemoLots: true);
                engine = ctrl.Engine;
            }
            else
            {
                station.UpdateLotteryChart(engine);
                Canvas.ForceUpdateCanvases();
            }

            Transform lots = station != null ? station.transform.Find("DrawLotsChart_Canvas") : null;
            Check(lots != null, "glyph: DrawLotsChart_Canvas exists under StarterRelicTableStation");
            if (lots == null) return (passed, failed, lines);

            // 1. Assert NO Text component under DrawLotsChart_Canvas contains □ or any forbidden Unicode glyph
            //    AND every character in every Text component is supported by its Font (font.HasCharacter).
            var texts = lots.GetComponentsInChildren<Text>(true);
            var badGlyphHits = new List<string>();
            var missingFontHits = new List<string>();
            foreach (var tx in texts)
            {
                if (tx == null || string.IsNullOrEmpty(tx.text)) continue;
                Font f = tx.font;
                foreach (char ch in tx.text)
                {
                    if (char.IsWhiteSpace(ch) || ch == '\n' || ch == '\r') continue;
                    if (ForbiddenGlyphs.Contains(ch))
                        badGlyphHits.Add($"{tx.gameObject.name}:U+{(int)ch:X4}('{ch}')");
                    if (f != null && !f.HasCharacter(ch))
                        missingFontHits.Add($"{tx.gameObject.name}:U+{(int)ch:X4}('{ch}')");
                }
            }
            Check(badGlyphHits.Count == 0,
                badGlyphHits.Count == 0
                    ? $"glyph: 0 forbidden Unicode symbol glyphs across {texts.Length} Text components on DrawLotsChart_Canvas"
                    : $"glyph: forbidden Unicode symbol glyphs found: {string.Join(", ", badGlyphHits)}");
            Check(missingFontHits.Count == 0,
                missingFontHits.Count == 0
                    ? $"glyph: 0 missing font characters (Font.HasCharacter) across {texts.Length} Text components on DrawLotsChart_Canvas"
                    : $"glyph: missing font characters: {string.Join(", ", missingFontHits)}");

            // 2. Assert LotCells_v25 rows use procedural Image sprites (0 Text children inside LotCells_v25)
            int totalCellImages = 0;
            int totalCellTexts = 0;
            int baseCount = 0, removedCount = 0, plusCount = 0;
            int validSpriteCount = 0;
            for (int r = 0; r < 5; r++)
            {
                Transform cells = lots.Find($"LotRow_{r}/LotCells_v25");
                if (cells == null) continue;
                totalCellTexts += cells.GetComponentsInChildren<Text>(true).Length;
                foreach (Transform ch in cells)
                {
                    var img = ch.GetComponent<Image>();
                    if (img != null)
                    {
                        totalCellImages++;
                        if (img.sprite != null && img.sprite.texture != null) validSpriteCount++;
                    }
                    if (ch.name == "LotBase") baseCount++;
                    else if (ch.name == "LotRemoved") removedCount++;
                    else if (ch.name == "LotPlus") plusCount++;
                }
            }
            Check(totalCellTexts == 0, $"glyph: LotCells_v25 uses 0 Text components (got {totalCellTexts})");
            Check(totalCellImages > 0 && validSpriteCount == totalCellImages,
                $"glyph: all {totalCellImages} lot cells use valid procedural Image sprites (valid={validSpriteCount}, base={baseCount}, removed={removedCount}, plus={plusCount})");

            // 2b. Header legend must stay main's unboxed text "× 移除   + 增加" and must not use the boxed cell sprites.
            Transform spriteLegend = lots.Find("LotsLegend_Sprites");
            Transform legendTf = lots.Find("LotsLegend");
            Text legendTx = legendTf != null ? legendTf.GetComponent<Text>() : null;
            int legendImages = 0;
            if (legendTf != null) legendImages += legendTf.GetComponentsInChildren<Image>(true).Length;
            if (spriteLegend != null) legendImages += spriteLegend.GetComponentsInChildren<Image>(true).Length;
            string legendText = legendTx != null ? legendTx.text : "";
            bool legendTextOk = legendTx != null && legendTx.enabled && legendTf.gameObject.activeInHierarchy
                && legendText == "× 移除   + 增加";
            bool noBoxedLegend = spriteLegend == null && legendImages == 0;
            Check(legendTextOk && noBoxedLegend,
                $"glyph: header legend is unboxed text '× 移除   + 增加' and does not use boxed cell sprites (text='{legendText}', spriteLegend={(spriteLegend != null)}, legendImages={legendImages})");

            // 2c. Verify 0 unsupported characters across non-excluded runtime Scripts/** against ForgeChinese.otf
            Font chineseFont = ForgeTax.UI.ForgeFontProvider.GetFont();
            var scriptHits = ScanNonExcludedRuntimeScriptsForUnsupportedChars(chineseFont);
            Check(scriptHits.Count == 0,
                scriptHits.Count == 0
                    ? "glyph: 0 unsupported symbol/emoji characters across all non-excluded runtime Scripts/**"
                    : $"glyph: {scriptHits.Count} unsupported char(s) in runtime Scripts/**: {string.Join("; ", scriptHits.GetRange(0, Math.Min(5, scriptHits.Count)))}");

            // 3. When running standalone with demo lots (iron_hoop + bent_nail + golden_nail + OssuaryTicketDamage=6),
            //    verify all 3 procedural icon kinds are exercised and rendered cleanly
            if (existingStation == null)
            {
                Check(baseCount > 0 && removedCount == 2 && plusCount == 12,
                    $"glyph: demo board exercises all 3 sprite types (base={baseCount}, removed={removedCount} [exp 2], plus={plusCount} [exp 12])");
            }

            return (passed, failed, lines);
        }

        private static readonly HashSet<string> ExcludedHudFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "MinimalHudController.cs",
            "RelicTriggerPopupController.cs",
            "SwordInfoOverlay.cs",
            "DragonIntroDialogueController.cs",
            "CoopHudOverlay.cs",
            "CoopLobbyOverlay.cs",
        };

        private static bool IsHanChar(char ch)
        {
            return (ch >= 0x4E00 && ch <= 0x9FFF) || (ch >= 0x3400 && ch <= 0x4DBF) || (ch >= 0xF900 && ch <= 0xFAFF);
        }

        private static List<string> ScanNonExcludedRuntimeScriptsForUnsupportedChars(Font font)
        {
            var hits = new List<string>();
            if (font == null) return hits;
            string scriptsRoot = Path.Combine(Application.dataPath, "_Project", "Scripts");
            if (!Directory.Exists(scriptsRoot)) return hits;
            var strRe = new System.Text.RegularExpressions.Regex("\"((?:[^\"\\\\]|\\\\.)*)\"");
            foreach (string file in Directory.GetFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories))
            {
                string norm = file.Replace('\\', '/');
                if (norm.Contains("/Scripts/Editor/") || norm.Contains("/Scripts/Multiplayer/")) continue;
                if (ExcludedHudFiles.Contains(Path.GetFileName(norm))) continue;
                string[] fileLines = File.ReadAllLines(file);
                bool inBlock = false;
                for (int i = 0; i < fileLines.Length; i++)
                {
                    string ln = fileLines[i];
                    if (inBlock)
                    {
                        int end = ln.IndexOf("*/", StringComparison.Ordinal);
                        if (end < 0) continue;
                        ln = ln.Substring(end + 2);
                        inBlock = false;
                    }
                    int bIdx;
                    while ((bIdx = ln.IndexOf("/*", StringComparison.Ordinal)) >= 0)
                    {
                        int eIdx = ln.IndexOf("*/", bIdx + 2, StringComparison.Ordinal);
                        if (eIdx >= 0) ln = ln.Remove(bIdx, eIdx - bIdx + 2);
                        else { ln = ln.Substring(0, bIdx); inBlock = true; break; }
                    }
                    // Strip // comments outside quotes
                    var codeSb = new StringBuilder();
                    bool inS = false, esc = false;
                    for (int k = 0; k < ln.Length; k++)
                    {
                        char c = ln[k];
                        if (inS)
                        {
                            codeSb.Append(c);
                            if (esc) esc = false;
                            else if (c == '\\') esc = true;
                            else if (c == '"') inS = false;
                        }
                        else
                        {
                            if (c == '/' && k + 1 < ln.Length && ln[k + 1] == '/') break;
                            if (c == '"') inS = true;
                            codeSb.Append(c);
                        }
                    }
                    foreach (System.Text.RegularExpressions.Match m in strRe.Matches(codeSb.ToString()))
                    {
                        string lit = m.Groups[1].Value;
                        foreach (char ch in lit)
                        {
                            if (ch < 0x20 || ch == '\r' || ch == '\n' || ch == '\t') continue;
                            if (!IsHanChar(ch) && !font.HasCharacter(ch))
                                hits.Add($"{Path.GetFileName(norm)}:{i + 1}:U+{(int)ch:X4}('{ch}')");
                        }
                    }
                }
            }
            return hits;
        }

        public static void RunAll()
        {
            string outPath = GetArg("-probeOut", Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs", "relic_glyph_probe.txt"));
            string dir = Path.GetDirectoryName(outPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var (passed, failed, lines) = RunChecks();
            var sb = new StringBuilder();
            foreach (var l in lines) sb.AppendLine(l);
            sb.AppendLine($"SUMMARY: {passed} passed, {failed} failed");
            File.WriteAllText(outPath, sb.ToString());
            Debug.Log(sb.ToString());
            if (failed > 0) EditorApplication.Exit(1);
        }

        public static void VerifyWebGLCompile()
        {
            string outDir = Path.Combine(Path.GetTempPath(), "forgetax_relic_glyph_webgl_check");
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);

            var settings = new ScriptCompilationSettings
            {
                group = BuildTargetGroup.WebGL,
                target = BuildTarget.WebGL,
                extraScriptingDefines = new[] { "WEIXINMINIGAME" },
                options = ScriptCompilationOptions.None
            };
            var res = PlayerBuildInterface.CompilePlayerScripts(settings, outDir);
            int asmCount = res.assemblies != null ? res.assemblies.Count : 0;
            Debug.Log($"[WebGL+WEIXINMINIGAME Compile] assemblies={asmCount}");
            if (asmCount == 0)
            {
                Debug.LogError("[WebGL+WEIXINMINIGAME Compile] FAILED: 0 assemblies compiled.");
                EditorApplication.Exit(1);
            }
        }
    }
}
