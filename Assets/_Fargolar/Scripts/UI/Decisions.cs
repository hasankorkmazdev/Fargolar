namespace Fargolar
{
    /// <summary>
    /// Oyuncudan onay isteyen kararlar. Her karar bir <see cref="Dialog"/> açar, bilgiyi gösterir;
    /// oyuncu kabul ederse uygulanır. Kararı nereden tetiklersen tetikle (birlik paneli, yerleşim menüsü)
    /// aynı pencere çıkar.
    /// </summary>
    public static class Decisions
    {
        /// <summary>Ava çıkma: süreyi ve bu arazideki av şansını gösterip onay ister.</summary>
        public static void StartHunt(Party p)
        {
            if (!p) return;
            if (p.State == PartyState.Bekliyor && !p.InHuntingGround)
            {
                MessageLog.Post("Burada av hayvanı yok. Bir av sahasına git (dev modunda F3, sonra R ile görünür).");
                return;
            }
            if (!p.CanHunt) return;

            Dialog.Show("Ava çık", HuntText(p), ("Ava çık", p.StartHunt), ("Vazgeç", null));
        }

        /// <summary>Ava çıkma penceresinin metni: süre ve bu arazideki av şansı.</summary>
        public static string HuntText(Party p)
        {
            Biome biome = p.CurrentBiome;
            string text =
                $"{p.LeaderName} ve {p.Members - 1} adamı {p.HuntDurationText} avlanır. Av sürerken birlik yerinde kalır; " +
                "yola çıkarsan av yarıda kalır.\n\n" +
                $"<b>Arazi:</b> {BiomeTable.Name(biome)}\n" +
                $"<b>Domuz şansı:</b> avcı başına günde %{p.BoarChancePerDay * 100f:0}";
            float fruit = p.FruitPerDayPerHunter * p.Members;
            if (fruit > 0f) text += $"\n<b>Meyve:</b> günde yaklaşık {fruit:0.#} sepet";
            return text;
        }
    }
}
