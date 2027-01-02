#if UNITY_EDITOR
using System;
using System.IO;
using System.Globalization;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.Workshop;

namespace ForgeTax.Editor
{
    public static class Calendar24DayProbe
    {
        private const string ScenePath = "Assets/_Project/Scenes/WorkshopMain.unity";

        /// <summary>
        /// Surgically updates ONLY Calendar_Canvas in WorkshopMain.unity to the full-month handwritten paper layout.
        /// Leaves all other scene objects untouched.
        /// </summary>
        [MenuItem("ForgeTax/Apply Full-Month Calendar to WorkshopMain Scene")]
        public static void ApplyCalendar24ToScene()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var cal = UnityEngine.Object.FindObjectOfType<DiegeticCalendarBoard>(true);
            if (cal == null) throw new Exception("[Calendar] DiegeticCalendarBoard not found in WorkshopMain.unity");

            GameObject canvasObj = cal.gameObject;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            for (int i = canvasObj.transform.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(canvasObj.transform.GetChild(i).gameObject);
            }

            WorkshopSceneBuilder.PopulateCalendarBoardCanvas(canvasObj, cal, font);
            EditorUtility.SetDirty(cal);
            EditorUtility.SetDirty(canvasObj);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Calendar] Surgically updated Calendar_Canvas in WorkshopMain.unity to full-month handwritten paper layout.");
        }

        public static void RunChecks(Action<bool, string> check, Action<string> info)
        {
            var cal = UnityEngine.Object.FindObjectOfType<DiegeticCalendarBoard>(true);
            check(cal != null, "p1-calendar: DiegeticCalendarBoard exists in WorkshopMain");
            if (cal == null) return;

            // 1. No grid cell images/colored blocks, no header bar, no endless text, no dragon mark
            bool hasHeaderBar = cal.transform.Find("CalendarHeaderStrip") != null || cal.transform.Find("Title") != null;
            bool hasEndlessText = cal.transform.Find("EndlessModeLine") != null || cal.GetComponentsInChildren<Text>(true).Length > 0;
            bool hasDragon = false;
            foreach (Transform t in cal.GetComponentsInChildren<Transform>(true))
                if (t.name.IndexOf("Dragon", StringComparison.OrdinalIgnoreCase) >= 0) hasDragon = true;
            int daySlotsWithCellBg = 0;
            for (int d = 1; d <= 31; d++)
            {
                Transform slot = cal.transform.Find("Day_" + d);
                if (slot != null && slot.GetComponent<Image>() != null) daySlotsWithCellBg++;
            }
            check(!hasHeaderBar && !hasEndlessText && !hasDragon && daySlotsWithCellBg == 0,
                $"p1-calendar: no header bar, no endless text, no dragon mark, 0 grid-cell Images (header={hasHeaderBar}, text={hasEndlessText}, dragon={hasDragon}, cellBg={daySlotsWithCellBg})");

            // 2. Months with 28, 29, 30, 31 days render exact active day counts
            var engine = new ForgeEngine();
            int c28 = CheckMonthLength(cal, engine, "2027-02-01", 1); // Feb 2027 = 28
            int c29 = CheckMonthLength(cal, engine, "2028-02-01", 1); // Feb 2028 (leap) = 29
            int c30 = CheckMonthLength(cal, engine, "2027-04-01", 1); // Apr 2027 = 30
            int c31 = CheckMonthLength(cal, engine, "2027-01-01", 1); // Jan 2027 = 31
            check(c28 == 28 && c29 == 29 && c30 == 30 && c31 == 31,
                $"p1-calendar: real month lengths 28/29/30/31 render exact slots (28={c28}, 29={c29}, 30={c30}, 31={c31})");

            // 3. Run starting on 15th of a 30-day month (2027-04-15), Day 1:
            // START circle at 15 (no digit 15), 1..14 crossed (14 crosses), scales on 17/20/23/26/29 (contract days 3,6,9,12,15)
            SetRunCalendar(engine, "2027-04-15", 1);
            cal.ForceRefresh(engine);
            bool d1StartAt15 = cal.startCircleImages[14].gameObject.activeSelf && !cal.dayNumberImages[14].gameObject.activeSelf && CountActive(cal.startCircleImages) == 1;
            bool d1NoExtraCircle = CountActive(cal.currentDayCircleImages) == 0; // START itself is the circle on Day 1
            int d1Crosses = CountActive(cal.pastDayCrossImages);
            bool d1ScalesMatchRef01 = CheckScalesSet(cal, new[] { 17, 20, 23, 26, 29 });
            check(d1StartAt15 && d1NoExtraCircle && d1Crosses == 14 && d1ScalesMatchRef01,
                $"p1-calendar: Apr 15 start Day 1 has START@15, 14 prior crosses, scales@17/20/23/26/29 (start15={d1StartAt15}, crosses={d1Crosses}, scalesOk={d1ScalesMatchRef01})");

            // 4. Same run on Day 5 (current date = Apr 19):
            // 1..18 except the START cell crossed (17 crosses), current-day red circle at 19, START still at 15 with no X
            SetRunCalendar(engine, "2027-04-15", 5);
            cal.ForceRefresh(engine);
            int d5Crosses = CountActive(cal.pastDayCrossImages);
            bool d5CircleAt19 = CountActive(cal.currentDayCircleImages) == 1 && cal.currentDayCircleImages[18].gameObject.activeSelf;
            bool d5StartAt15 = cal.startCircleImages[14].gameObject.activeSelf;
            bool d5NoCrossOnStart = !cal.pastDayCrossImages[14].gameObject.activeSelf;
            bool d5DigitHiddenOnStart = !cal.dayNumberImages[14].gameObject.activeSelf;
            check(d5Crosses == 17 && d5CircleAt19 && d5StartAt15 && d5NoCrossOnStart && d5DigitHiddenOnStart,
                $"p1-calendar: Apr 15 start Day 5 (Apr 19) has 17 crosses (1..18 except START@15), red circle@19, START@15 kept without X (crosses={d5Crosses}, circle19={d5CircleAt19}, start15={d5StartAt15}, noCrossOnStart={d5NoCrossOnStart}, digitHidden={d5DigitHiddenOnStart})");

            // 4b. START word sprite replaces the digit (ref_01: red circle with hand-written START instead of 15)
            SetRunCalendar(engine, "2027-04-15", 1);
            cal.ForceRefresh(engine);
            float startInk = DiegeticCalendarBoard.MeasureStartWordInkFraction();
            bool startSpriteIsCircle = cal.startCircleImages[14].sprite == DiegeticCalendarBoard.GetStartCircleSprite();
            bool startDigitHidden = !cal.dayNumberImages[14].gameObject.activeSelf;
            check(startInk > 0.06f && startSpriteIsCircle && startDigitHidden,
                $"p1-calendar: START cell shows the hand-written START word inside the red circle instead of the digit (innerInkFraction={startInk:F3}, startSprite={startSpriteIsCircle}, digitHidden={startDigitHidden})");

            // 4c. Digit size: two-digit ink width should be 60-70% of the cell pitch (ref_01 measured ~0.64)
            float pitch = WorkshopSceneBuilder.CalendarColumnPitch;
            var s16 = cal.transform.Find("Day_16");
            var s17 = cal.transform.Find("Day_17");
            if (s16 != null && s17 != null)
                pitch = Mathf.Abs(((RectTransform)s17).anchoredPosition.x - ((RectTransform)s16).anchoredPosition.x);
            float ratioSum = 0f; int ratioN = 0; float hSum = 0f;
            var ratioParts = new System.Text.StringBuilder();
            foreach (int dn in new[] { 16, 18, 19, 22, 24, 25, 27, 30 })
            {
                Rect b = DiegeticCalendarBoard.GetHandwrittenDayNumberInkBounds(dn);
                var img = cal.dayNumberImages[dn - 1];
                float rectW = img.rectTransform.sizeDelta.x;
                float rectH = img.rectTransform.sizeDelta.y;
                float wCanvas = b.width / DiegeticCalendarBoard.DayNumberTextureWidth * rectW;
                float hCanvas = b.height / DiegeticCalendarBoard.DayNumberTextureHeight * rectH;
                ratioSum += wCanvas / pitch; hSum += hCanvas; ratioN++;
                ratioParts.Append($"{dn}:{wCanvas / pitch:F3} ");
            }
            float digitRatio = ratioSum / ratioN;
            info($"p1-calendar: digit ink width / cell pitch per day [{ratioParts.ToString().Trim()}] pitch={pitch:F1}");
            check(digitRatio >= 0.60f && digitRatio <= 0.70f,
                $"p1-calendar: two-digit ink width is 60-70% of cell pitch (mean={digitRatio:F3}, ref_01~0.64)");

            // 4d. Digit stroke width / cell pitch ~0.048 (accepted 0.045-0.055), ref_01 measured ~0.047
            float strokeRectW = cal.dayNumberImages[21].rectTransform.sizeDelta.x;
            float strokeCanvas = DiegeticCalendarBoard.GetDigitStrokeWidthCanvas(strokeRectW);
            float strokeRatio = strokeCanvas / pitch;
            check(strokeRatio >= 0.045f && strokeRatio <= 0.055f,
                $"p1-calendar: digit stroke width / cell pitch is 0.045-0.055 (ratio={strokeRatio:F4}, stroke={strokeCanvas:F2}, pitch={pitch:F1}, ref_01~0.047)");

            // 5. Cross-month rollover into May 2027 on Day 24 (Apr 15 + 23 = May 8):
            // Displays May 2027 (31 days), NO START on May page, days 1..7 crossed (7 crosses), red circle@8,
            // contract days in May: May 1=day17, May 2=day18(scale), May 5=day21(scale), May 8=day24(scale),
            // May 11=day27(scale endless), May 14=day30(scale), May 17=day33, May 20=day36, May 23=day39, May 26=day42, May 29=day45
            SetRunCalendar(engine, "2027-04-15", 24);
            cal.ForceRefresh(engine);
            bool flippedMay = cal.DisplayedYear == 2027 && cal.DisplayedMonth == 5 && CountActiveSlots(cal) == 31;
            bool noStartOnNextMonth = CountActive(cal.startCircleImages) == 0;
            int mayCrosses = CountActive(cal.pastDayCrossImages);
            bool mayCircleAt8 = CountActive(cal.currentDayCircleImages) == 1 && cal.currentDayCircleImages[7].gameObject.activeSelf;
            bool mayScales = CheckScalesSet(cal, new[] { 2, 5, 8, 11, 14, 17, 20, 23, 26, 29 });
            check(flippedMay && noStartOnNextMonth && mayCrosses == 7 && mayCircleAt8 && mayScales,
                $"p1-calendar: cross-month flip to May 2027 (Day 24 = May 8) renders 31 days, 0 START, 7 crosses, circle@8, scales incl. endless (flip={flippedMay}, crosses={mayCrosses}, circle8={mayCircleAt8}, scales={mayScales})");

            // 6. Mid-endless after month flip (Day 30 = May 14): 13 crosses, red circle@14, scales continue
            SetRunCalendar(engine, "2027-04-15", 30);
            cal.ForceRefresh(engine);
            int d30Crosses = CountActive(cal.pastDayCrossImages);
            bool d30CircleAt14 = CountActive(cal.currentDayCircleImages) == 1 && cal.currentDayCircleImages[13].gameObject.activeSelf;
            bool d30ScaleAt14 = cal.merchantVisitIconImages[13].gameObject.activeSelf;
            check(d30Crosses == 13 && d30CircleAt14 && d30ScaleAt14,
                $"p1-calendar: endless Day 30 (May 14) has 13 crosses, red circle@14, merchant scale@14 (crosses={d30Crosses}, circle14={d30CircleAt14}, scale14={d30ScaleAt14})");

            // 7. Save/load round-trip preserves CalendarStartDate & renders identical calendar
            var engSave = new ForgeEngine();
            SetRunCalendar(engSave, "2028-02-10", 12); // Feb 2028 leap year, Day 12 = Feb 21
            string json = engSave.SaveToJson();
            var engLoad = new ForgeEngine();
            bool loaded = engLoad.LoadFromJson(json);
            cal.ForceRefresh(engLoad);
            bool savePreserved = loaded
                && engLoad.State.CalendarStartDate == "2028-02-10"
                && cal.DisplayedYear == 2028 && cal.DisplayedMonth == 2
                && CountActiveSlots(cal) == 29
                && cal.startCircleImages[9].gameObject.activeSelf
                && cal.currentDayCircleImages[20].gameObject.activeSelf;
            check(savePreserved,
                $"p1-calendar: SaveToJson/LoadFromJson preserves CalendarStartDate='2028-02-10' & identical 29-day calendar (loaded={loaded}, date='{engLoad.State.CalendarStartDate}')");

            // 8. Old save without calendarStartDate derives stable startDate = today - (Day - 1) and persists it
            string oldJson = "{\"day\":5,\"phase\":0,\"gold\":1234}";
            var engOld = new ForgeEngine();
            bool oldLoaded = engOld.LoadFromJson(oldJson);
            string expectedDerived = DateTime.Now.Date.AddDays(-4).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string resaved = engOld.SaveToJson();
            var engOldReload = new ForgeEngine();
            bool oldReloaded = engOldReload.LoadFromJson(resaved);
            check(oldLoaded && oldReloaded && engOld.State.CalendarStartDate == expectedDerived && engOldReload.State.CalendarStartDate == expectedDerived,
                $"p1-calendar: old save without calendarStartDate derives '{expectedDerived}' and persists on resave (actual='{engOld.State.CalendarStartDate}')");

            // Restore fresh Day 1 state
            var engReset = new ForgeEngine();
            cal.ForceRefresh(engReset);
        }

        public static void RunStandaloneCli()
        {
            string outDir = GetCliArg("-probeOut");
            if (string.IsNullOrEmpty(outDir))
                outDir = Path.Combine(Application.dataPath, "..", "Logs", "ProbeOutput");
            Directory.CreateDirectory(outDir);

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            int passed = 0, failed = 0;
            var lines = new System.Text.StringBuilder();
            Action<bool, string> check = (ok, msg) =>
            {
                if (ok) passed++; else failed++;
                string line = $"[CalendarProbe] {(ok ? "PASS" : "FAIL")} {msg}";
                lines.AppendLine(line);
                Debug.Log(line);
            };
            Action<string> info = msg =>
            {
                string line = $"[CalendarProbe] INFO {msg}";
                lines.AppendLine(line);
                Debug.Log(line);
            };

            RunChecks(check, info);

            string summary = $"[CalendarProbe] SUMMARY: {passed} passed, {failed} failed";
            lines.AppendLine(summary);
            Debug.Log(summary);
            File.WriteAllText(Path.Combine(outDir, "p1_calendar_probe.log"), lines.ToString());

            // Capture screenshots at 20:9 (1600x720) and 19.5:9 (1560x720):
            // 1) Start on 15th (Apr 15, 30-day month) Day 5 (Apr 19)
            // 2) Mid-endless after month flip (Apr 15 start -> Day 30 = May 14, 31-day month)
            // 3) Start on 15th Day 1 (direct match to ref_01_anvil.jpg)
            var cal = UnityEngine.Object.FindObjectOfType<DiegeticCalendarBoard>(true);
            var cam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>(true);
            if (cal != null && cam != null)
            {
                var engine = new ForgeEngine();
                (string tag, string startDate, int day)[] shots =
                {
                    ("start15_day1", "2027-04-15", 1),
                    ("start15_day5", "2027-04-15", 5),
                    ("endless_flip_day30", "2027-04-15", 30),
                };
                foreach (var s in shots)
                {
                    SetRunCalendar(engine, s.startDate, s.day);
                    cal.ForceRefresh(engine);
                    Canvas.ForceUpdateCanvases();
                    CaptureAnvilView(cam, Path.Combine(outDir, $"after_{s.tag}_20x9_1600x720.png"), 1600, 720);
                    CaptureAnvilView(cam, Path.Combine(outDir, $"after_{s.tag}_19p5x9_1560x720.png"), 1560, 720);
                }
                // Default anvil/forge viewpoint (gameplay camera) for paper size/position comparison with ref_01_anvil.jpg
                foreach (var res in new[] { ("20x9_1600x720", 1600, 720), ("19p5x9_1560x720", 1560, 720), ("16x9_1280x720", 1280, 720) })
                {
                    SetRunCalendar(engine, "2027-04-15", 1);
                    cal.ForceRefresh(engine);
                    Canvas.ForceUpdateCanvases();
                    CaptureCamera(cam, Path.Combine(outDir, $"after_gameplay_start15_day1_{res.Item1}.png"), res.Item2, res.Item3);
                }
                cal.ForceRefresh(new ForgeEngine());
            }

            if (failed > 0) EditorApplication.Exit(1);
        }

        public static void VerifyWebGLWeChatCompile()
        {
            var res = UnityEditor.Build.Player.PlayerBuildInterface.CompilePlayerScripts(
                new UnityEditor.Build.Player.ScriptCompilationSettings
                {
                    target = BuildTarget.WebGL,
                    group = BuildTargetGroup.WebGL,
                    extraScriptingDefines = new[] { "WEIXINMINIGAME" },
                },
                "Temp/WebGLWeChatCompileCheck");
            int asmCount = res.assemblies != null ? res.assemblies.Count : 0;
            Debug.Log($"[WebGLCompileVerify] PASS assemblies={asmCount}");
            if (asmCount == 0) EditorApplication.Exit(1);
        }

        private static int CheckMonthLength(DiegeticCalendarBoard cal, ForgeEngine engine, string startDate, int day)
        {
            SetRunCalendar(engine, startDate, day);
            cal.ForceRefresh(engine);
            return CountActiveSlots(cal);
        }

        private static bool CheckScalesSet(DiegeticCalendarBoard cal, int[] expectedDaysOfMonth)
        {
            var set = new System.Collections.Generic.HashSet<int>(expectedDaysOfMonth);
            int daysInMonth = cal.DisplayedDaysInMonth;
            for (int d = 1; d <= 31; d++)
            {
                bool active = cal.merchantVisitIconImages[d - 1] != null && cal.merchantVisitIconImages[d - 1].gameObject.activeSelf;
                bool expect = d <= daysInMonth && set.Contains(d);
                if (active != expect) return false;
            }
            return true;
        }

        private static int CountActiveSlots(DiegeticCalendarBoard cal)
        {
            int c = 0;
            for (int i = 0; i < cal.daySlotRoots.Length; i++)
                if (cal.daySlotRoots[i] != null && cal.daySlotRoots[i].activeSelf) c++;
            return c;
        }

        private static int CountActive(Image[] arr)
        {
            if (arr == null) return 0;
            int c = 0;
            for (int i = 0; i < arr.Length; i++)
                if (arr[i] != null && arr[i].gameObject.activeSelf) c++;
            return c;
        }

        private static void SetRunCalendar(ForgeEngine engine, string startDateYmd, int day)
        {
            engine.State.CalendarStartDate = startDateYmd;
            engine.State.Day = day;
        }

        private static void CaptureAnvilView(Camera cam, string filePath, int width, int height)
        {
            Vector3 oldPos = cam.transform.position;
            Quaternion oldRot = cam.transform.rotation;
            float oldFov = cam.fieldOfView;
            RenderTexture oldTarget = cam.targetTexture;

            cam.transform.position = new Vector3(-1.35f, 1.98f, 1.65f);
            cam.transform.LookAt(new Vector3(-1.62f, 2.02f, 4.02f));
            cam.fieldOfView = 52f;

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;

            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(filePath, tex.EncodeToPNG());

            cam.targetTexture = oldTarget;
            RenderTexture.active = prev;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);

            cam.transform.position = oldPos;
            cam.transform.rotation = oldRot;
            cam.fieldOfView = oldFov;
        }

        private static void CaptureCamera(Camera cam, string filePath, int width, int height)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            var oldTarget = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(filePath, tex.EncodeToPNG());
            cam.targetTexture = oldTarget;
            RenderTexture.active = prev;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static string GetCliArg(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == flag) return args[i + 1];
            return null;
        }
    }
}
#endif
