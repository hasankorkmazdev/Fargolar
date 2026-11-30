using System.Collections.Generic;
using UnityEngine;

namespace Fargolar
{
    /// <summary>
    /// Sencer's village: population, food store and development stage.
    /// People in the party eat from their own supplies; those in the village eat from the store.
    /// </summary>
    [RequireComponent(typeof(Settlement))]
    public class Village : MonoBehaviour
    {
        public static Village PlayerVillage { get; private set; }

        [Tooltip("Total population (party included). GDD: 25.")]
        [SerializeField] int population = 25;
        [Tooltip("Food in the store. GDD: 175 in total at the start; 9 of it is carried by the party.")]
        [SerializeField] float food = 166f;
        [Tooltip("1 food = one person's food for one day.")]
        [SerializeField] float foodPerPersonPerDay = 1f;
        [Tooltip("Number of days the store must last for the food need to count as met.")]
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

        /// <summary>Needs of the survival stage (GDD: food, water, shelter, fuel).</summary>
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
