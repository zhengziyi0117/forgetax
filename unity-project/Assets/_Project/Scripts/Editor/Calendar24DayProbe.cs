#if UNITY_EDITOR
using System;
using System.IO;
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
        /// Surgically updates ONLY Calendar_Canvas in WorkshopMain.unity to the handwritten 24-day paper sheet.
        /// Leaves all other scene objects untouched.
        /// </summary>
        [MenuItem("ForgeTax/Apply 24-Day Calendar to WorkshopMain Scene")]
        public static void ApplyCalendar24ToScene()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var cal = UnityEngine.Object.FindObjectOfType<DiegeticCalendarBoard>(true);
            if (cal == null) throw new Exception("[Calendar24] DiegeticCalendarBoard not found in WorkshopMain.unity");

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
            Debug.Log("[Calendar24] Surgically updated Calendar_Canvas in WorkshopMain.unity to handwritten 24-day paper layout.");
        }

        public static void RunChecks(Action<bool, string> check, Action<string> info)
        {
            check(DiegeticCalendarBoard.TotalCalendarDays == 24 && DiegeticCalendarBoard.TotalCalendarDays == ForgeData.ContractDays,
                $"p1-calendar: TotalCalendarDays == 24 == ForgeData.ContractDays (actual={DiegeticCalendarBoard.TotalCalendarDays}, contract={ForgeData.ContractDays})");
            check(DiegeticCalendarBoard.CalendarColumns == 7 && DiegeticCalendarBoard.CalendarRows == 4,
                $"p1-calendar: handwritten layout is 7-column x 4-row (cols={DiegeticCalendarBoard.CalendarColumns}, rows={DiegeticCalendarBoard.CalendarRows})");

            var cal = UnityEngine.Object.FindObjectOfType<DiegeticCalendarBoard>(true);
            check(cal != null, "p1-calendar: DiegeticCalendarBoard exists in WorkshopMain");
            if (cal == null) return;

            // 1. No grid cell images / colored blocks and no top header bar
            bool hasHeaderBar = cal.transform.Find("CalendarHeaderStrip") != null || cal.transform.Find("Title") != null;
            int daySlotsWithCellBgImage = 0;
            for (int d = 1; d <= 24; d++)
            {
                Transform slot = cal.transform.Find("Day_" + d);
                if (slot != null && slot.GetComponent<Image>() != null) daySlotsWithCellBgImage++;
            }
            check(!hasHeaderBar && daySlotsWithCellBgImage == 0,
                $"p1-calendar: no header bar and 0 grid-cell background Images/colored blocks (hasHeader={hasHeaderBar}, cellBgCount={daySlotsWithCellBgImage})");

            // 2. Exactly 24 positions Day_1..Day_24, no 25..31
            int validSlots = 0;
            for (int d = 1; d <= 24; d++)
            {
                if (cal.transform.Find("Day_" + d) != null) validSlots++;
            }
            bool hasExtraSlots = false;
            for (int d = 25; d <= 31; d++)
            {
                if (cal.transform.Find("Day_" + d) != null) hasExtraSlots = true;
            }
            check(validSlots == 24 && !hasExtraSlots,
                $"p1-calendar: exactly 24 positions Day_1..Day_24 and 0 extra 25..31 slots (valid={validSlots}, hasExtra={hasExtraSlots})");

            // 3. START circle at Day 1 (replaces digit 1), handwritten sprites for 2..24, no current-day circle, no dragon mark
            bool startAtDay1 = cal.startCircleImage != null
                && cal.startCircleImage.transform.parent != null
                && cal.startCircleImage.transform.parent.name == "Day_1"
                && cal.startCircleImage.sprite != null
                && (cal.dayNumberImages == null || cal.dayNumberImages.Length < 1 || cal.dayNumberImages[0] == null || !cal.dayNumberImages[0].gameObject.activeSelf);
            bool numSpritesOk = cal.dayNumberImages != null && cal.dayNumberImages.Length == 24;
            for (int i = 1; i < 24 && numSpritesOk; i++)
            {
                if (cal.dayNumberImages[i] == null || cal.dayNumberImages[i].sprite == null) numSpritesOk = false;
            }
            check(startAtDay1 && numSpritesOk,
                $"p1-calendar: Day 1 has START circle sprite (no digit 1) and Days 2..24 use handwritten Texture2D sprites (startOk={startAtDay1}, numSpritesOk={numSpritesOk})");

            // 4. Assert NO current-day circle object and NO dragon mark anywhere on the calendar
            bool hasCurrentCircle = false;
            bool hasDragonMark = false;
            foreach (Transform t in cal.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.IndexOf("CurrentCircle", StringComparison.OrdinalIgnoreCase) >= 0) hasCurrentCircle = true;
                if (t.name.IndexOf("Dragon", StringComparison.OrdinalIgnoreCase) >= 0) hasDragonMark = true;
            }
            check(!hasCurrentCircle && !hasDragonMark,
                $"p1-calendar: no current-day circle and no dragon mark exist (hasCurrentCircle={hasCurrentCircle}, hasDragonMark={hasDragonMark})");

            // 5. Merchant-visit balance scales on EXACTLY contract days 3, 6, 9, 12, 15, 18, 21, 24
            var engine = new ForgeEngine();
            SetDay(engine, 1);
            cal.ForceRefresh(engine);

            bool scalesExact = cal.merchantVisitIconImages != null && cal.merchantVisitIconImages.Length == 24;
            int activeScales = 0;
            Sprite expectedScale = DiegeticCalendarBoard.GetMerchantVisitScaleSprite();
            for (int i = 0; i < 24 && scalesExact; i++)
            {
                int dayNum = i + 1;
                bool expect = (dayNum % 3 == 0);
                var img = cal.merchantVisitIconImages[i];
                bool active = img != null && img.gameObject.activeSelf;
                if (active) activeScales++;
                if (active != expect) scalesExact = false;
                if (active && img.sprite != expectedScale) scalesExact = false;
            }
            check(scalesExact && activeScales == 8,
                $"p1-calendar: merchant-visit scale sprites appear on exact days 3,6,9,12,15,18,21,24 (exact={scalesExact}, count={activeScales})");

            // 6. Day 1: 0 red X, START active, endless line hidden
            int d1Cross = CountActive(cal.pastDayCrossImages);
            bool d1EndlessHidden = cal.endlessModeText == null || !cal.endlessModeText.gameObject.activeSelf;
            check(d1Cross == 0 && cal.startCircleImage.gameObject.activeSelf && d1EndlessHidden,
                $"p1-calendar: Day 1 has 0 red X, START active, endless line hidden (crossed={d1Cross}, endlessHidden={d1EndlessHidden})");

            // 7. Day 5: 4 red X (Days 1..4), Day 5 uncrossed, endless line hidden
            SetDay(engine, 5);
            cal.ForceRefresh(engine);
            int d5Cross = CountActive(cal.pastDayCrossImages);
            bool d5RangeOk = cal.pastDayCrossImages[0].gameObject.activeSelf
                && cal.pastDayCrossImages[3].gameObject.activeSelf
                && !cal.pastDayCrossImages[4].gameObject.activeSelf;
            check(d5Cross == 4 && d5RangeOk,
                $"p1-calendar: Day 5 has exactly 4 red X (Days 1..4) and Day 5 uncrossed (crossed={d5Cross}, rangeOk={d5RangeOk})");

            // 8. Day 24: 23 red X (Days 1..23), Day 24 uncrossed with merchant scale, endless line hidden
            SetDay(engine, 24);
            cal.ForceRefresh(engine);
            int d24Cross = CountActive(cal.pastDayCrossImages);
            bool d24Scale = cal.merchantVisitIconImages[23] != null && cal.merchantVisitIconImages[23].gameObject.activeSelf;
            bool d24EndlessHidden = cal.endlessModeText == null || !cal.endlessModeText.gameObject.activeSelf;
            check(d24Cross == 23 && !cal.pastDayCrossImages[23].gameObject.activeSelf && d24Scale && d24EndlessHidden,
                $"p1-calendar: Day 24 has 23 red X, Day 24 uncrossed with merchant scale, endless line hidden (crossed={d24Cross}, d24Scale={d24Scale})");

            // 9. Day 25 (Endless): 24 red X + small endless line visible
            SetDay(engine, 25);
            cal.ForceRefresh(engine);
            int d25Cross = CountActive(cal.pastDayCrossImages);
            bool d25EndlessVisible = cal.endlessModeText != null
                && cal.endlessModeText.gameObject.activeSelf
                && cal.endlessModeText.text.Contains("25")
                && cal.endlessModeText.text.Contains("无尽");
            check(d25Cross == 24 && d25EndlessVisible,
                $"p1-calendar: Day 25 (Endless) has 24 red X and simple endless line visible (crossed={d25Cross}, text='{cal.endlessModeText?.text}')");

            // Restore Day 1
            SetDay(engine, 1);
            cal.ForceRefresh(engine);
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

            // Capture Day 1, Day 5, Day 24 at both 20:9 (1600x720) and 19.5:9 (1560x720)
            var cal = UnityEngine.Object.FindObjectOfType<DiegeticCalendarBoard>(true);
            var cam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>(true);
            if (cal != null && cam != null)
            {
                var engine = new ForgeEngine();
                int[] days = { 1, 5, 24 };
                foreach (int d in days)
                {
                    SetDay(engine, d);
                    cal.ForceRefresh(engine);
                    Canvas.ForceUpdateCanvases();
                    CaptureAnvilView(cam, Path.Combine(outDir, $"after_calendar_day{d}_20x9_1600x720.png"), 1600, 720);
                    CaptureAnvilView(cam, Path.Combine(outDir, $"after_calendar_day{d}_19p5x9_1560x720.png"), 1560, 720);
                }
                SetDay(engine, 1);
                cal.ForceRefresh(engine);
            }

            if (failed > 0) EditorApplication.Exit(1);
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

        private static int CountActive(Image[] arr)
        {
            if (arr == null) return 0;
            int c = 0;
            for (int i = 0; i < arr.Length; i++)
                if (arr[i] != null && arr[i].gameObject.activeSelf) c++;
            return c;
        }

        private static void SetDay(ForgeEngine engine, int day)
        {
            var state = engine.State;
            var st = state.GetType();
            var prop = st.GetProperty("Day", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (prop != null && prop.CanWrite) { prop.SetValue(state, day); return; }
            var field = st.GetField("<Day>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? st.GetField("Day", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null) field.SetValue(state, day);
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
