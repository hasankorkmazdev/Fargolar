using System;
using UnityEngine;

namespace Fargolar
{
    /// <summary>Yetenekler. Ayrıntı: Docs/Skill.md</summary>
    public enum SkillType
    {
        Avcilik,
        Hekimlik,
        Kahyalik,
        Ticaret,
        Liderlik,
        Iliski,
        YolBulma,
        Lojistik,
    }

    public static class SkillInfo
    {
        public const int Count = 8;
        public const int MaxLevel = 10;

        static readonly string[] names = { "Avcılık", "Hekimlik", "Kâhyalık", "Ticaret", "Liderlik", "İlişki", "Yol bulma", "Lojistik" };
        static readonly string[] groups = { "Hayatta kalma", "Hayatta kalma", "Yönetim", "Yönetim", "Liderlik", "Liderlik", "Yolculuk", "Yolculuk" };
        static readonly string[] descriptions =
        {
            "Daha çok ve daha hızlı av",
            "Yaralı ve hasta tedavisi",
            "Köy verimi, yapıların daha hızlı tamamlanması",
            "Daha iyi alış ve satış fiyatları",
            "Daha büyük birlik, daha yüksek moral",
            "Beylerle ilişki ve anlaşmalar, köye yeni insan çekme",
            "Haritada hızlı hareket; av, iz ve tehlikeyi fark etme",
            "Daha az erzak tüketimi, daha çok yük taşıma",
        };

        // Prototipte etkisi ve deneyim kaynağı olan yetenekler.
        static readonly bool[] implemented = { true, false, false, false, false, false, true, true };

        public static string Name(SkillType t) => names[(int)t];
        public static string Group(SkillType t) => groups[(int)t];
        public static string Description(SkillType t) => descriptions[(int)t];
        public static bool IsImplemented(SkillType t) => implemented[(int)t];

        /// <summary>Bir seviyeye ulaşmak için gereken toplam deneyim.</summary>
        public static float XpForLevel(int level) => 50f * level * (level + 1) / 2f;
    }

    /// <summary>Bir karakterin yetenekleri. Kullandıkça artar.</summary>
    [Serializable]
    public class SkillSet
    {
        [SerializeField] float[] xp = new float[SkillInfo.Count];

        public event Action<SkillType, int> LeveledUp;

        float[] Xps
        {
            get
            {
                if (xp == null || xp.Length != SkillInfo.Count) Array.Resize(ref xp, SkillInfo.Count);
                return xp;
            }
        }

        public float Xp(SkillType t) => Xps[(int)t];

        public int Level(SkillType t)
        {
            float value = Xps[(int)t];
            int level = 0;
            while (level < SkillInfo.MaxLevel && value >= SkillInfo.XpForLevel(level + 1)) level++;
            return level;
        }

        public void AddXp(SkillType t, float amount)
        {
            if (amount <= 0f) return;
            int before = Level(t);
            Xps[(int)t] += amount;
            int after = Level(t);
            if (after > before)
            {
                MessageLog.Post($"{SkillInfo.Name(t)} yeteneği {after}. seviyeye yükseldi.");
                LeveledUp?.Invoke(t, after);
            }
        }
    }
}
