using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Fargolar
{
    /// <summary>
    /// Developer tool. If the game is started with "-autotest &lt;folder&gt;", it plays the core flow by itself
    /// (village menu, window stack, hunt modal, depot, trip to Granax, skills), takes screenshots and quits.
    /// If a check fails it logs "[AutoTest] FAIL" and exits with code 1. Without the argument it does nothing.
    /// </summary>
    public class AutoTest : MonoBehaviour
    {
        string dir;
        int shotIndex;
        int failures;
        Vector2 huntPoint;

        IEnumerator Start()
        {
            dir = GetArg("-autotest");
            if (string.IsNullOrEmpty(dir)) yield break;
            Directory.CreateDirectory(dir);
            Debug.Log("[AutoTest] Started: " + dir);

            // Real mouse/touch input must not disturb the test; keep running even when the window is not focused.
            if (WorldInput.Instance) WorldInput.Instance.enabled = false;
            Application.runInBackground = true;

            var party = Party.Instance;
            var hud = Hud.Instance;
            var windows = hud.Windows;
            var time = GameTime.Instance;
            var cam = CameraController.Instance;
            var village = Village.PlayerVillage;

            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("start");

            hud.SettlementWindow.Show(village.Settlement);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("village");
            Check(time.IsPaused, "time should stop while the settlement menu is open");
            Check(!windows.BlocksWorld, "the settlement menu should not block the map");

            // Skills on top of the menu; Esc closes only the top one
            hud.SkillsWindow.Open();
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("menu_and_skills");
            Check(windows.Top == hud.SkillsWindow, "the last opened window should be on top");
            windows.HandleBack();
            Check(windows.Top == hud.SettlementWindow && time.IsPaused, "Esc should close only the top window");

            // Hunting is only possible in a Wildlife field: move to the hunting ground nearest the village.
            var resources = ResourceMap.Instance;
            bool groundFound = resources && resources.FindNearest(ResourceType.Wildlife, village.Settlement.Position, 8f, out huntPoint);
            Check(groundFound, "there should be a Wildlife field near the village (within 8 units); paint one with the resource painter (Fargolar menu)");
            if (groundFound) party.TeleportTo(huntPoint);
            Check(party.CanHunt, "the party should be able to hunt in a hunting ground");

            // Modal: going hunting. It is modal; the map is not clickable until an option is chosen.
            Decisions.StartHunt(party);
            var modal = windows.Top as Modal;
            Check(modal != null && windows.BlocksWorld, "the hunt modal should open and block the map");
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("hunt_modal");
            if (modal != null)
            {
                modal.Cancelable = false;
                windows.HandleBack();
                Check(windows.Top == modal, "a non-cancelable modal should not close with Esc");
                modal.ChooseForTest(0); // first option: "Ava çık" (the button event is queued and handled next frame)
                yield return null;
                yield return null;
            }
            Check(party.State == PartyState.Hunting, "accepting should start the hunt");
            Check(!windows.AnyOpen && !time.IsPaused, "going hunting should close the menu and let time run");

            time.SetSpeed(2);
            yield return WaitWhile(() => party.State == PartyState.Hunting, 30f);
            yield return Shot("hunt_done");

            hud.SettlementWindow.Show(village.Settlement);
            yield return null;
            party.UnloadToVillage(village, 2f);
            hud.SettlementWindow.Refresh();
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("depot");
            windows.CloseAll();

            var granax = Settlement.All.FirstOrDefault(s => s.Faction == "Granax");
            if (granax)
            {
                party.MoveTo(granax);
                time.SetSpeed(2);
                yield return new WaitForSecondsRealtime(1.5f);
                cam.SetZoom(14f);
                cam.FocusOn(party.transform.position);
                yield return Shot("traveling");
                yield return WaitWhile(() => party.State == PartyState.Traveling, 40f);
                cam.FocusOn(party.transform.position);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("granax");
                windows.CloseAll();
            }

            hud.SkillsWindow.Open();
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("skills");
            windows.CloseAll();

            cam.SetZoom(30f);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("full_map");

            // Each settlement's map icon and visit window
            var settlements = Settlement.All.ToList();
            for (int i = 0; i < settlements.Count; i++)
            {
                cam.SetZoom(6f);
                cam.FocusOn(settlements[i].Position);
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Shot($"settlement{i + 1}_map");
                hud.SettlementWindow.Show(settlements[i]);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot($"settlement{i + 1}_window");
                windows.CloseAll();
            }

            // Walkability: mountains and rivers can only be crossed at passes and bridges. A path from Granax to Koç
            // must exist; the dev overlay shows impassable areas in red, passes in yellow and bridges in blue.
            var koc = Settlement.All.FirstOrDefault(s => s.Faction == "Koç Hanedanlığı");
            if (granax && koc)
            {
                party.TeleportTo(granax.Position, granax); // same as Ctrl + click in dev mode
                Check(party.CurrentSettlement == granax && party.State == PartyState.Idle, "the teleported party should be idle in Granax");
                party.MoveTo(koc);
                Check(party.State == PartyState.Traveling, "a walking path from Granax to Koç should be found");

                // When crossing a river by bridge, the path should go from one end of the bridge to the other, over the image
                var route = party.CurrentPath;
                Bridge crossed = null;
                for (int i = 0; route != null && i + 1 < route.Count && !crossed; i++)
                    crossed = Bridge.All.FirstOrDefault(b =>
                        (Vector2.Distance(route[i], b.EndA) < 0.01f && Vector2.Distance(route[i + 1], b.EndB) < 0.01f) ||
                        (Vector2.Distance(route[i], b.EndB) < 0.01f && Vector2.Distance(route[i + 1], b.EndA) < 0.01f));
                Check(crossed, "the Granax-Koç path should cross a bridge");

                // Koç is inside the mountains: the path there should follow the trail in the pass (the road carved into the map)
                Trail followed = null;
                int onTrail = 0;
                foreach (var trail in Trail.All)
                {
                    int count = route == null ? 0 : route.Count(p => trail.Points.Any(q => (q - p).sqrMagnitude < 1e-6f));
                    if (count > onTrail)
                    {
                        onTrail = count;
                        followed = trail;
                    }
                }
                Check(onTrail >= 3, "the Granax-Koç path should follow the trail through the Koç pass");
                if (followed)
                {
                    time.TogglePause();
                    cam.SetZoom(6f);
                    cam.FocusOn(followed.Points[followed.Points.Length / 2]);
                    yield return new WaitForSecondsRealtime(0.3f);
                    yield return Shot("trail");
                    time.TogglePause();
                }
                if (crossed)
                {
                    time.TogglePause(); // keep the party from walking so the path line on the bridge stays visible
                    cam.SetZoom(5f);
                    cam.FocusOn(crossed.Center);
                    yield return new WaitForSecondsRealtime(0.3f);
                    yield return Shot("bridge_crossing");
                    time.TogglePause();
                }
                Vector2 mid = (granax.Position + koc.Position) * 0.5f;
                cam.SetZoom(9f);
                cam.FocusOn(mid);
                yield return null;
                DevMode.TestAt((Vector2)cam.Cam.WorldToScreenPoint(mid));
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("path_passes");
                DevMode.TestAt(null);
                party.Stop();
            }

            var bridges = GameObject.Find("Bridges");
            if (bridges && bridges.transform.childCount > 0)
            {
                var nearest = bridges.transform.Cast<Transform>()
                    .OrderBy(b => Vector2.Distance(b.position, village.transform.position)).First();
                cam.SetZoom(5f);
                cam.FocusOn(nearest.position);
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Shot("bridge");
            }

            // Dev mode: coordinate box as if the cursor were over the village
            cam.SetZoom(8f);
            cam.FocusOn(village.transform.position);
            yield return null;
            DevMode.TestAt((Vector2)cam.Cam.WorldToScreenPoint(village.transform.position));
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("dev_mode");
            DevMode.TestResourceOverlay(ResourceType.Wildlife);
            DevMode.TestAt((Vector2)cam.Cam.WorldToScreenPoint(huntPoint));
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("resource_wildlife");
            DevMode.TestResourceOverlay(null);
            DevMode.TestAt(null);

            yield return UiChecks(hud, party, village, windows, time);

            Check(!windows.AnyOpen && !time.IsPaused, "no window should be left open and time should not be paused at the end of the test");
            Debug.Log(failures == 0 ? "[AutoTest] Done." : $"[AutoTest] Done, {failures} FAILED.");
            Application.Quit(failures == 0 ? 0 : 1);
        }

        /// <summary>
        /// UI checks: transparent containers do not swallow clicks, the modal blocks clicks on the map,
        /// the button closes the window; Turkish glyphs and the layout at a phone aspect ratio (screenshots).
        /// </summary>
        IEnumerator UiChecks(Hud hud, Party party, Village village, WindowManager windows, GameTime time)
        {
            windows.CloseAll();
            yield return null;
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Check(!IsOverUi(center), "with no window open there should be no UI at the screen centre (transparent containers must not swallow clicks)");

            var modal = Modal.Show("Ava çık", Decisions.HuntText(party), ("Ava çık", null), ("Vazgeç", null));
            yield return new WaitForSecondsRealtime(0.3f);
            Check(IsOverUi(center), "the EventSystem should see the open modal (clicks on the map must be blocked)");
            Debug.Log("[AutoTest] At screen centre: " +
                string.Join(", ", uiHits.Select(h => $"{(h.gameObject ? h.gameObject.name : "?")} ({h.module?.GetType().Name})")));
            modal.ChooseForTest(1); // "Vazgeç" (cancel)
            yield return null;
            yield return null;
            Check(!windows.AnyOpen && !time.IsPaused, "\"Vazgeç\" should close the modal and let time run");
            Check(!IsOverUi(center), "after the modal closes, clicks should reach the map");

            // Turkish glyphs: the title uses the roll's font (FargolarSC), the text uses LiberationSans
            Modal.Show("Ğğ Şş İi ı Çç Öö Üü",
                "Türkçe harf denemesi: ağaç, şölen, İğdır, ılık, çömlek, üzüm.\nĞŞİIÇÖÜ ğşiıçöü", ("Tamam", null));
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("turkish_glyphs");
            windows.CloseAll();

            // Phone aspect ratio (19.5:9, at half size): settlement menu with a modal on top
            Screen.SetResolution(1170, 540, FullScreenMode.Windowed);
            yield return new WaitForSecondsRealtime(1f);
            hud.SettlementWindow.Show(village.Settlement);
            Modal.Show("Ava çık", Decisions.HuntText(party), ("Ava çık", null), ("Vazgeç", null));
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("phone");
            windows.CloseAll();
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            yield return new WaitForSecondsRealtime(1f);
        }

        readonly List<RaycastResult> uiHits = new List<RaycastResult>();

        /// <summary>Whether there is UI at the screen point; the same method WorldInput uses to block clicks on the map.</summary>
        bool IsOverUi(Vector2 screenPos)
        {
            var es = EventSystem.current;
            uiHits.Clear();
            if (!es) return false;
            es.RaycastAll(new PointerEventData(es) { position = screenPos }, uiHits);
            return uiHits.Count > 0;
        }

        void Check(bool ok, string what)
        {
            if (ok) return;
            failures++;
            Debug.LogError("[AutoTest] FAIL: " + what);
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            shotIndex++;
            string path = Path.Combine(dir, $"{shotIndex:00}_{name}.png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[AutoTest] Screenshot: " + path);
            yield return null;
            yield return null;
        }

        static IEnumerator WaitWhile(Func<bool> condition, float timeoutSeconds)
        {
            float start = Time.realtimeSinceStartup;
            while (condition() && Time.realtimeSinceStartup - start < timeoutSeconds) yield return null;
        }

        static string GetArg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
