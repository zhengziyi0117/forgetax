#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.UI;
using ForgeTax.Workshop;

namespace ForgeTax.Editor
{
    public static class Calendar24DayProbe
    {
        private const string ScenePath = "Assets/_Project/Scenes/WorkshopMain.unity";

        /// <summary>
        /// Surgically updates ONLY Calendar_Canvas in WorkshopMain.unity to the 24-day 7x4 contract layout.
        /// Leaves all other scene objects untouched.
        /// </summary>
        [MenuItem("ForgeTax/Apply 24-Day Calendar to WorkshopMain Scene")]
        public static void ApplyCalendar24ToScene()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var cal = UnityEngine.Object.FindObjectOfType<DiegeticCalendarBoard>(true);
            if (cal == null) throw new Exception("[Calendar24] DiegeticCalendarBoard not found in WorkshopMain.unity");

            GameObject canvasObj = cal.gameObject;
            Font font = cal.titleText != null && cal.titleText.font != null
                ? cal.titleText.font
                : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Preserve only the background panel Image on the root if present; destroy old child cells/header
            for (int i = canvasObj.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = canvasObj.transform.GetChild(i);
                UnityEngine.Object.DestroyImmediate(child.gameObject);
            }

            // Resize PanelBg to match new 760x540 4-row board
            Transform panelBg = canvasObj.transform.Find("PanelBg");
            if (panelBg != null)
            {
                var pRt = panelBg.GetComponent<RectTransform>();
                if (pRt != null)
                {
                    pRt.anchorMin = Vector2.zero;
                    pRt.anchorMax = Vector2.one;
                    pRt.offsetMin = Vector2.zero;
                    pRt.offsetMax = Vector2.zero;
                }
            }

            WorkshopSceneBuilder.PopulateCalendarBoardCanvas(canvasObj, cal, font);
            EditorUtility.SetDirty(cal);
            EditorUtility.SetDirty(canvasObj);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Calendar24] Surgically updated Calendar_Canvas in WorkshopMain.unity to 24-day 7x4 layout.");
        }

        public static void RunChecks(Action<bool, string> check, Action<string> info)
        {
            check(DiegeticCalendarBoard.TotalCalendarDays == 24 && DiegeticCalendarBoard.TotalCalendarDays == ForgeData.ContractDays,
                $"p1-calendar: TotalCalendarDays == 24 == ForgeData.ContractDays (actual={DiegeticCalendarBoard.TotalCalendarDays}, contract={ForgeData.ContractDays})");
            check(DiegeticCalendarBoard.CalendarColumns == 7 && DiegeticCalendarBoard.CalendarRows == 4,
                $"p1-calendar: grid is 7x4 (cols={DiegeticCalendarBoard.CalendarColumns}, rows={DiegeticCalendarBoard.CalendarRows})");

            var cal = UnityEngine.Object.FindObjectOfType<DiegeticCalendarBoard>(true);
            check(cal != null, "p1-calendar: DiegeticCalendarBoard exists in WorkshopMain");
            if (cal == null) return;

            int cellCount = cal.dayCellTexts != null ? cal.dayCellTexts.Length : 0;
            bool hasExtraCells = false;
            for (int d = 25; d <= 31; d++)
            {
                if (cal.transform.Find("Day_" + d) != null) hasExtraCells = true;
            }
            check(cellCount == 24 && !hasExtraCells,
                $"p1-calendar: calendar has exactly 24 cells Day_1..Day_24 and 0 extra 25..31 cells (cellCount={cellCount}, hasExtra={hasExtraCells})");

            bool numberingOk = cellCount == 24;
            for (int i = 0; i < cellCount && i < 24; i++)
            {
                if (cal.dayCellTexts[i] == null || cal.dayCellTexts[i].text != (i + 1).ToString())
                    numberingOk = false;
            }
            check(numberingOk, "p1-calendar: day cell numbering is strictly 1..24");

            bool hasSpriteOverlays = cal.pastDayCrossImages != null && cal.pastDayCrossImages.Length == 24
                                  && cal.currentDayCircleImages != null && cal.currentDayCircleImages.Length == 24
                                  && cal.tributeIconImages != null && cal.tributeIconImages.Length == 24;
            bool noUnicodeTextCrosses = (cal.pastDayCrossTexts == null || cal.pastDayCrossTexts.Length == 0);
            check(hasSpriteOverlays && noUnicodeTextCrosses,
                $"p1-calendar: uses Image/Texture2D sprite overlays with 0 Unicode cross texts (sprites={hasSpriteOverlays}, noUnicode={noUnicodeTextCrosses})");

            var eng = new ForgeEngine(new SystemRng(2027));
            eng.StartNewRun();

            int CountActive(Image[] arr)
            {
                int n = 0;
                if (arr == null) return 0;
                for (int i = 0; i < arr.Length; i++) if (arr[i] != null && arr[i].gameObject.activeSelf) n++;
                return n;
            }

            // Day 1: 0 crossed off, Day 1 circled
            eng.State.Day = 1;
            cal.ForceRefresh(eng);
            int d1Cross = CountActive(cal.pastDayCrossImages);
            bool d1Circle = CountActive(cal.currentDayCircleImages) == 1 && cal.currentDayCircleImages[0].gameObject.activeSelf;
            check(d1Cross == 0 && d1Circle, $"p1-calendar: Day 1 has 0 crossed-off cells & Day 1 circled (crossed={d1Cross}, circleOk={d1Circle})");

            // Day 5: 4 crossed off (Days 1..4), Day 5 circled
            eng.State.Day = 5;
            cal.ForceRefresh(eng);
            int d5Cross = CountActive(cal.pastDayCrossImages);
            bool d5RangeOk = cal.pastDayCrossImages[0].gameObject.activeSelf && cal.pastDayCrossImages[3].gameObject.activeSelf && !cal.pastDayCrossImages[4].gameObject.activeSelf;
            bool d5Circle = CountActive(cal.currentDayCircleImages) == 1 && cal.currentDayCircleImages[4].gameObject.activeSelf;
            check(d5Cross == 4 && d5RangeOk && d5Circle, $"p1-calendar: Day 5 has 4 crossed-off cells (1..4) & Day 5 circled (crossed={d5Cross}, rangeOk={d5RangeOk}, circleOk={d5Circle})");

            // Day 24: 23 crossed off (Days 1..23), Day 24 circled + dragon icon active
            eng.State.Day = 24;
            cal.ForceRefresh(eng);
            int d24Cross = CountActive(cal.pastDayCrossImages);
            bool d24Circle = CountActive(cal.currentDayCircleImages) == 1 && cal.currentDayCircleImages[23].gameObject.activeSelf;
            bool d24Dragon = cal.tributeIconImages[23] != null && cal.tributeIconImages[23].gameObject.activeSelf && cal.tributeIconImages[23].sprite == DiegeticCalendarBoard.GetDragonMarkSprite();
            check(d24Cross == 23 && d24Circle && d24Dragon, $"p1-calendar: Day 24 has 23 crossed-off cells, Day 24 circled & dragon endgame mark (crossed={d24Cross}, circleOk={d24Circle}, dragonOk={d24Dragon})");

            // Day 25 (Endless): all 24 contract days crossed off, 0 circles on 1..24
            eng.State.Day = 25;
            cal.ForceRefresh(eng);
            int d25Cross = CountActive(cal.pastDayCrossImages);
            int d25Circles = CountActive(cal.currentDayCircleImages);
            check(d25Cross == 24 && d25Circles == 0, $"p1-calendar: Day 25 (Endless) crosses off all 24 contract days with 0 active circles (crossed={d25Cross}, circles={d25Circles})");

            // Restore Day 1 state cleanly
            eng.State.Day = 1;
            cal.ForceRefresh(eng);
        }

        [MenuItem("ForgeTax/Run P1 24-Day Calendar Probe + Screenshots")]
        public static void RunStandaloneCli()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            string outDir = ResolveOutDir();
            Directory.CreateDirectory(outDir);

            int pass = 0, fail = 0;
            var sb = new System.Text.StringBuilder();
            void Check(bool cond, string msg)
            {
                if (cond) { pass++; sb.AppendLine("[CalendarProbe] PASS " + msg); Debug.Log("[CalendarProbe] PASS " + msg); }
                else { fail++; sb.AppendLine("[CalendarProbe] FAIL " + msg); Debug.LogError("[CalendarProbe] FAIL " + msg); }
            }
            void Info(string msg) { sb.AppendLine("[CalendarProbe] INFO " + msg); Debug.Log("[CalendarProbe] INFO " + msg); }

            RunChecks(Check, Info);
            string summary = $"[CalendarProbe] SUMMARY: {pass} passed, {fail} failed";
            sb.AppendLine(summary);
            Debug.Log(summary);
            File.WriteAllText(Path.Combine(outDir, "p1_calendar_probe.log"), sb.ToString());

            // Capture AFTER 20:9 & 19.5:9 screenshots (Day 5 & Day 24)
            CaptureAfterShots(outDir);

            if (fail > 0) throw new Exception(summary);
        }

        private static void CaptureAfterShots(string outDir)
        {
            var ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>(true);
            var hud = UnityEngine.Object.FindObjectOfType<MinimalHudController>(true);
            var cal = UnityEngine.Object.FindObjectOfType<DiegeticCalendarBoard>(true);
            var wallProb = UnityEngine.Object.FindObjectOfType<DiegeticWallProbBoard>(true);
            var mainCam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
            var hudCanvas = GameObject.Find("MinimalHUD_Canvas")?.GetComponent<Canvas>();
            if (ctrl == null || hud == null || cal == null || mainCam == null || hudCanvas == null) return;

            var eng = new ForgeEngine(new SystemRng(2027));
            eng.StartNewRun();
            typeof(ForgeGameController).GetProperty("Engine").SetValue(ctrl, eng);
            hud.Bind(ctrl);
            var mm = typeof(MinimalHudController).GetField("_mainMenuOpen", BindingFlags.Instance | BindingFlags.NonPublic);
            if (mm != null) mm.SetValue(hud, false);

            eng.State.Day = 5;
            cal.ForceRefresh(eng);
            if (wallProb != null) wallProb.Refresh(eng);
            hud.Refresh(eng, WorkshopStation.AnvilAndProbBoard);
            CaptureRes(mainCam, hudCanvas, 1600, 720, Path.Combine(outDir, "after_calendar_day5_20x9_1600x720.png"));
            CaptureRes(mainCam, hudCanvas, 1560, 720, Path.Combine(outDir, "after_calendar_day5_19p5x9_1560x720.png"));

            eng.State.Day = 24;
            cal.ForceRefresh(eng);
            if (wallProb != null) wallProb.Refresh(eng);
            hud.Refresh(eng, WorkshopStation.AnvilAndProbBoard);
            CaptureRes(mainCam, hudCanvas, 1600, 720, Path.Combine(outDir, "after_calendar_day24_20x9_1600x720.png"));
        }

        private static void CaptureRes(Camera cam, Canvas hudCanvas, int w, int h, string filePath)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 2;
            cam.targetTexture = rt;
            cam.aspect = (float)w / h;
            hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            hudCanvas.worldCamera = cam;
            hudCanvas.planeDistance = 0.5f;
            var scaler = hudCanvas.GetComponent<CanvasScaler>();
            if (scaler != null) scaler.referenceResolution = new Vector2(1280, 720);
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(filePath, tex.EncodeToPNG());
            RenderTexture.active = prev;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        private static string ResolveOutDir()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], "-probeOut", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(args[i + 1]))
                    return args[i + 1];
            string projRoot = Directory.GetParent(Application.dataPath).FullName;
            return Path.Combine(projRoot, "Logs", "ProbeOutput");
        }
    }
}
#endif
