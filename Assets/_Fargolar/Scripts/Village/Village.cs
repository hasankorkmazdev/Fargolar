using System.Collections.Generic;
using UnityEngine;

namespace Fargolar
{
    /// <summary>
    /// Sencer'in köyü: nüfus, erzak deposu ve gelişim aşaması.
    /// Birlikteki kişiler kendi yüklerinden yer; köydekiler depodan.
    /// </summary>
    [RequireComponent(typeof(Settlement))]
    public class Village : MonoBehaviour
    {
        public static Village PlayerVillage { get; private set; }

        [Tooltip("Toplam nüfus (birlik dahil). GDD: 25.")]
        [SerializeField] int population = 25;
        [Tooltip("Depodaki erzak. GDD: başlangıçta toplam 175; 9'u birliğin yükünde.")]
        [SerializeField] float food = 166f;
        [Tooltip("1 erzak = 1 kişinin 1 günlük yiyeceği.")]
        [SerializeField] float foodPerPersonPerDay = 1f;
        [Tooltip("Yiyecek ihtiyacının karşılanmış sayılması için deponun yetmesi gereken gün.")]
        [SerializeField] float comfortableDays = 7f;

        public struct Need
        {
            public string Name;
            public string Status;
            public bool Met;
        }

        public Settlement Settlement { get; private set; }
        public int Population => population;
        public float Food => food;
        public int Residents => Mathf.Max(0, population - (Party.Instance ? Party.Instance.Members : 0));
        public float DailyNeed => Residents * foodPerPersonPerDay;
        public float DaysOfFood => DailyNeed > 0f ? food / DailyNeed : 999f;
        public string StageName => "1. Hayatta kalma";

        bool warnedLow;
        bool warnedEmpty;

        void Awake()
        {
            Settlement = GetComponent<Settlement>();
            if (PlayerVillage == null) PlayerVillage = this;
        }

        void Start()
        {
            GameTime.Instance.HourPassed += OnHour;
        }

        void OnDestroy()
        {
            if (GameTime.Instance) GameTime.Instance.HourPassed -= OnHour;
            if (PlayerVillage == this) PlayerVillage = null;
        }

        void OnHour()
        {
            float need = DailyNeed / 24f;
            if (food >= need)
            {
                food -= need;
            }
            else
            {
                food = 0f;
                if (!warnedEmpty)
                {
                    MessageLog.Post("Köyde erzak bitti! İnsanlar aç.");
                    warnedEmpty = true;
                }
            }

            if (DaysOfFood < 2f && food > 0f && !warnedLow)
            {
                MessageLog.Post("Köyün erzakı 2 günden az kaldı.");
                warnedLow = true;
            }
            if (DaysOfFood >= 3f) warnedLow = false;
            if (food > 0f) warnedEmpty = false;
        }

        public void AddFood(float amount) => food += Mathf.Max(0f, amount);

        public float TakeFood(float amount)
        {
            float taken = Mathf.Clamp(amount, 0f, food);
            food -= taken;
            return taken;
        }

        /// <summary>Hayatta kalma aşamasının ihtiyaçları (GDD: yiyecek, su, barınma, yakacak).</summary>
        public List<Need> SurvivalNeeds()
        {
            return new List<Need>
            {
                new Need
                {
                    Name = "Yiyecek",
                    Met = DaysOfFood >= comfortableDays,
                    Status = $"{DaysOfFood:0.#} gün yeter (hedef {comfortableDays:0} gün)",
                },
                new Need { Name = "Su", Met = true, Status = "Köyün yanında dere var" },
                new Need { Name = "Barınma", Met = false, Status = "Yapı sistemi henüz yok" },
                new Need { Name = "Yakacak", Met = false, Status = "Odun toplama henüz yok" },
            };
        }
    }
}
