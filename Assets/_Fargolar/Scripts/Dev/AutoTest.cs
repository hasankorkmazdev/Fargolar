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
    /// Geliştirici aracı. Oyun "-otomatikTest klasör" ile başlatılırsa temel akışı
    /// kendisi oynar (köy menüsü, pencere yığını, av kararı, depo, Granax'a yolculuk, yetenekler), ekran görüntüleri alır
    /// ve kapanır. Bir denetim tutmazsa "[OtomatikTest] HATA" yazar ve 1 koduyla çıkar. Argüman yoksa hiçbir şey yapmaz.
    /// </summary>
    public class AutoTest : MonoBehaviour
    {
        string dir;
        int shotIndex;
        int failures;
        Vector2 huntPoint;

        IEnumerator Start()
        {
            dir = GetArg("-otomatikTest");
            if (string.IsNullOrEmpty(dir)) yield break;
            Directory.CreateDirectory(dir);
            Debug.Log("[OtomatikTest] Başladı: " + dir);

            // Gerçek fare/dokunma testi bozmasın; pencere odakta olmasa da çalışsın.
            if (WorldInput.Instance) WorldInput.Instance.enabled = false;
            Application.runInBackground = true;

            var party = Party.Instance;
            var hud = Hud.Instance;
            var windows = hud.Windows;
            var time = GameTime.Instance;
            var cam = CameraController.Instance;
            var village = Village.PlayerVillage;

            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("baslangic");

            hud.SettlementWindow.Show(village.Settlement);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("koy");
            Check(time.IsPaused, "yerleşim menüsü açıkken zaman durmalı");
            Check(!windows.BlocksWorld, "yerleşim menüsü haritayı kapatmamalı");

            // Yetenekler menünün üstünde; Esc yalnız üsttekini kapatır
            hud.SkillsWindow.Open();
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("menu_ve_yetenekler");
            Check(windows.Top == hud.SkillsWindow, "son açılan pencere en üstte olmalı");
            windows.HandleBack();
            Check(windows.Top == hud.SettlementWindow && time.IsPaused, "Esc yalnız üstteki pencereyi kapatmalı");

            // Av yalnız Hayvan sahasında: köye en yakın av sahasına geç.
            var resources = ResourceMap.Instance;
            bool groundFound = resources && resources.FindNearest(ResourceType.Hayvan, village.Settlement.Position, 8f, out huntPoint);
            Check(groundFound, "köyün yakınında (8 birim) bir Hayvan sahası olmalı (Fargolar > Kaynak Sahalarını Boya)");
            if (groundFound) party.TeleportTo(huntPoint);
            Check(party.CanHunt, "av sahasında ava çıkılabilmeli");

            // Karar penceresi: ava çıkma. Kipli; seçilmeden harita tıklanmaz.
            Decisions.StartHunt(party);
            var dialog = windows.Top as Dialog;
            Check(dialog != null && windows.BlocksWorld, "ava çıkma karar penceresi açılmalı ve haritayı kapatmalı");
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("av_karari");
            if (dialog != null)
            {
                dialog.Cancelable = false;
                windows.HandleBack();
                Check(windows.Top == dialog, "iptal edilemez karar penceresi Esc ile kapanmamalı");
                dialog.ChooseForTest(0); // ilk seçenek: "Ava çık" (buton olayı sıraya girer, sonraki karede işlenir)
                yield return null;
                yield return null;
            }
            Check(party.State == PartyState.Avda, "kabul edince av başlamalı");
            Check(!windows.AnyOpen && !time.IsPaused, "ava çıkınca menü kapanmalı, zaman akmalı");

            time.SetSpeed(2);
            yield return WaitWhile(() => party.State == PartyState.Avda, 30f);
            yield return Shot("av_bitti");

            hud.SettlementWindow.Show(village.Settlement);
            yield return null;
            party.UnloadToVillage(village, 2f);
            hud.SettlementWindow.Refresh();
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("depo");
            windows.CloseAll();

            var granax = Settlement.All.FirstOrDefault(s => s.Faction == "Granax");
            if (granax)
            {
                party.MoveTo(granax);
                time.SetSpeed(2);
                yield return new WaitForSecondsRealtime(1.5f);
                cam.SetZoom(14f);
                cam.FocusOn(party.transform.position);
                yield return Shot("yolda");
                yield return WaitWhile(() => party.State == PartyState.Yolda, 40f);
                cam.FocusOn(party.transform.position);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("granax");
                windows.CloseAll();
            }

            hud.SkillsWindow.Open();
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("yetenekler");
            windows.CloseAll();

            cam.SetZoom(30f);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("tum_harita");

            // Her yerleşimin haritadaki simgesi ve ziyaret penceresi
            var settlements = Settlement.All.ToList();
            for (int i = 0; i < settlements.Count; i++)
            {
                cam.SetZoom(6f);
                cam.FocusOn(settlements[i].Position);
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Shot($"yerlesim{i + 1}_harita");
                hud.SettlementWindow.Show(settlements[i]);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot($"yerlesim{i + 1}_pencere");
                windows.CloseAll();
            }

            // Yürünebilirlik: dağlar ve nehirler yalnız geçit ve köprüden geçilir. Granax'tan Koç'a yol bulunmalı;
            // dev katmanında geçilmez yerler kırmızı, geçitler sarı, köprüler mavi görünür.
            var koc = Settlement.All.FirstOrDefault(s => s.Faction == "Koç Hanedanlığı");
            if (granax && koc)
            {
                party.TeleportTo(granax.Position, granax); // dev modundaki Ctrl + tık ile aynı
                Check(party.CurrentSettlement == granax && party.State == PartyState.Bekliyor, "ışınlanan birlik Granax'ta beklemeli");
                party.MoveTo(koc);
                Check(party.State == PartyState.Yolda, "Granax'tan Koç'a yürüyerek yol bulunmalı");

                // Nehir köprüden geçilirken yol köprünün bir ucundan öbürüne, resmin üstünden gitmeli
                var route = party.CurrentPath;
                Bridge crossed = null;
                for (int i = 0; route != null && i + 1 < route.Count && !crossed; i++)
                    crossed = Bridge.All.FirstOrDefault(b =>
                        (Vector2.Distance(route[i], b.EndA) < 0.01f && Vector2.Distance(route[i + 1], b.EndB) < 0.01f) ||
                        (Vector2.Distance(route[i], b.EndB) < 0.01f && Vector2.Distance(route[i + 1], b.EndA) < 0.01f));
                Check(crossed, "Granax-Koç yolu bir köprünün üstünden geçmeli");

                // Koç dağın içinde: oraya giden yol geçitteki patikayı (haritada oyulmuş yolu) izlemeli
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
                Check(onTrail >= 3, "Granax-Koç yolu Koç geçidindeki patikadan gitmeli");
                if (followed)
                {
                    time.TogglePause();
                    cam.SetZoom(6f);
                    cam.FocusOn(followed.Points[followed.Points.Length / 2]);
                    yield return new WaitForSecondsRealtime(0.3f);
                    yield return Shot("patika");
                    time.TogglePause();
                }
                if (crossed)
                {
                    time.TogglePause(); // köprüdeki yol çizgisi görünsün diye birlik yürümesin
                    cam.SetZoom(5f);
                    cam.FocusOn(crossed.Center);
                    yield return new WaitForSecondsRealtime(0.3f);
                    yield return Shot("kopru_gecisi");
                    time.TogglePause();
                }
                Vector2 mid = (granax.Position + koc.Position) * 0.5f;
                cam.SetZoom(9f);
                cam.FocusOn(mid);
                yield return null;
                DevMode.TestAt((Vector2)cam.Cam.WorldToScreenPoint(mid));
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("yol_gecitler");
                DevMode.TestAt(null);
                party.Stop();
            }

            var bridges = GameObject.Find("Kopruler");
            if (bridges && bridges.transform.childCount > 0)
            {
                var nearest = bridges.transform.Cast<Transform>()
                    .OrderBy(b => Vector2.Distance(b.position, village.transform.position)).First();
                cam.SetZoom(5f);
                cam.FocusOn(nearest.position);
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Shot("kopru");
            }

            // Dev modu: köyün üstünde imleç varmış gibi koordinat kutusu
            cam.SetZoom(8f);
            cam.FocusOn(village.transform.position);
            yield return null;
            DevMode.TestAt((Vector2)cam.Cam.WorldToScreenPoint(village.transform.position));
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("dev_modu");
            DevMode.TestResourceOverlay(ResourceType.Hayvan);
            DevMode.TestAt((Vector2)cam.Cam.WorldToScreenPoint(huntPoint));
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("kaynak_hayvan");
            DevMode.TestResourceOverlay(null);
            DevMode.TestAt(null);

            yield return UiChecks(hud, party, village, windows, time);

            Check(!windows.AnyOpen && !time.IsPaused, "test sonunda pencere açık ya da zaman durmuş kalmamalı");
            Debug.Log(failures == 0 ? "[OtomatikTest] Bitti." : $"[OtomatikTest] Bitti, {failures} HATA.");
            Application.Quit(failures == 0 ? 0 : 1);
        }

        /// <summary>
        /// Arayüz denetimleri: saydam kaplar tıklamayı yutmuyor mu, karar penceresi haritaya tıklamayı engelliyor mu,
        /// buton pencereyi kapatıyor mu; Türkçe harfler ve telefon oranında görünüm (ekran görüntüsü).
        /// </summary>
        IEnumerator UiChecks(Hud hud, Party party, Village village, WindowManager windows, GameTime time)
        {
            windows.CloseAll();
            yield return null;
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Check(!IsOverUi(center), "pencere yokken ekranın ortasında arayüz olmamalı (saydam kaplar tıklamayı yutmamalı)");

            var dialog = Dialog.Show("Ava çık", Decisions.HuntText(party), ("Ava çık", null), ("Vazgeç", null));
            yield return new WaitForSecondsRealtime(0.3f);
            Check(IsOverUi(center), "karar penceresi açıkken EventSystem onu görmeli (haritaya tıklama engellenmeli)");
            Debug.Log("[OtomatikTest] Ekran ortasında: " +
                string.Join(", ", uiHits.Select(h => $"{(h.gameObject ? h.gameObject.name : "?")} ({h.module?.GetType().Name})")));
            dialog.ChooseForTest(1); // "Vazgeç"
            yield return null;
            yield return null;
            Check(!windows.AnyOpen && !time.IsPaused, "Vazgeç karar penceresini kapatmalı, zaman akmalı");
            Check(!IsOverUi(center), "karar penceresi kapanınca tıklama haritaya geçmeli");

            // Türkçe harfler: başlık rulodaki yazı tipiyle (FargolarSC), metin LiberationSans
            Dialog.Show("Ğğ Şş İi ı Çç Öö Üü",
                "Türkçe harf denemesi: ağaç, şölen, İğdır, ılık, çömlek, üzüm.\nĞŞİIÇÖÜ ğşiıçöü", ("Tamam", null));
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("turkce_harfler");
            windows.CloseAll();

            // Telefon oranı (19.5:9, yarı boyda): yerleşim menüsü ve üstünde karar penceresi
            Screen.SetResolution(1170, 540, FullScreenMode.Windowed);
            yield return new WaitForSecondsRealtime(1f);
            hud.SettlementWindow.Show(village.Settlement);
            Dialog.Show("Ava çık", Decisions.HuntText(party), ("Ava çık", null), ("Vazgeç", null));
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("telefon");
            windows.CloseAll();
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            yield return new WaitForSecondsRealtime(1f);
        }

        readonly List<RaycastResult> uiHits = new List<RaycastResult>();

        /// <summary>Ekran noktasında arayüz var mı; WorldInput'un haritaya tıklamayı engellerken kullandığı yöntem.</summary>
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
            Debug.LogError("[OtomatikTest] HATA: " + what);
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            shotIndex++;
            string path = Path.Combine(dir, $"{shotIndex:00}_{name}.png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[OtomatikTest] Ekran görüntüsü: " + path);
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
