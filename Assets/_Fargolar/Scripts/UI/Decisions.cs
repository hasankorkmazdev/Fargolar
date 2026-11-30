namespace Fargolar
{
    /// <summary>
    /// Decisions that ask the player for confirmation. Each one opens a <see cref="Modal"/> that shows the
    /// details and is applied if the player accepts. Wherever a decision is triggered from (party panel,
    /// settlement menu), the same window appears.
    /// </summary>
    public static class Decisions
    {
        /// <summary>Going hunting: shows the duration and the hunting odds on this terrain, then asks for confirmation.</summary>
        public static void StartHunt(Party p)
        {
            if (!p) return;
            if (p.State == PartyState.Idle && !p.InHuntingGround)
            {
                MessageLog.Post("Burada av hayvanı yok. Bir av sahasına git (dev modunda F3, sonra R ile görünür).");
                return;
            }
            if (!p.CanHunt) return;

            Modal.Show("Ava çık", HuntText(p), ("Ava çık", p.StartHunt), ("Vazgeç", null));
        }

        /// <summary>Body text of the hunting modal: duration and the hunting odds on this terrain.</summary>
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
