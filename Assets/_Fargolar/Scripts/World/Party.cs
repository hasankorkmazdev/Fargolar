using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Fargolar
{
    public enum PartyState
    {
        Bekliyor,
        Yolda,
        Avda,
    }

    /// <summary>
    /// Oyuncunun birliği (Sencer ve adamları). Haritada yürür, avlanır, erzak taşır.
    /// Hız araziye ve Yol bulma yeteneğine göre değişir.
    /// </summary>
    public class Party : MonoBehaviour
    {
        public static Party Instance { get; private set; }

        [SerializeField] string leaderName = "Sencer";
        [Tooltip("Sencer + 2 adam (GDD: Av görevi).")]
        [SerializeField] int members = 3;
        [Tooltip("Birliğin taşıdığı erzak.")]
        [SerializeField] float carriedFood = 9f;
        [SerializeField] float foodPerPersonPerDay = 1f;
        [Tooltip("Ovada saatte kaç dünya birimi yol alınır.")]
        [SerializeField] float baseSpeed = 1.6f;
        [SerializeField] Settlement startSettlement;
        [SerializeField] LineRenderer pathLine;
        [SerializeField] SkillSet skills = new SkillSet();

        [Header("Av")]
        [Tooltip("Av süresi (oyun saati). GDD: 1-2 gün.")]
        [SerializeField] Vector2 huntHoursRange = new Vector2(24f, 48f);
        [Tooltip("GDD: Domuz = 80 erzak.")]
        [SerializeField] int boarFood = 80;
        [Tooltip("GDD: 1 sepet meyve = 1 erzak.")]
        [SerializeField] int fruitBasketFood = 1;

        public string LeaderName => leaderName;
        public int Members => members;
        public float CarriedFood => carriedFood;
        public SkillSet Skills => skills;
        public PartyState State { get; private set; }
        public Settlement CurrentSettlement { get; private set; }
        public Settlement Destination { get; private set; }
        public float HuntHoursLeft { get; private set; }
        /// <summary>Gidilen yolun noktaları (yolda değilse null).</summary>
        public IReadOnlyList<Vector2> CurrentPath => path;

        public Biome CurrentBiome => BiomeMap.Instance ? BiomeMap.Instance.GetBiome(transform.position) : Biome.Ova;
        public float DailyNeed => members * foodPerPersonPerDay * LogisticsFactor;
        /// <summary>Av yalnız Hayvan sahasında yapılır (ResourceMap, elle boyanır).</summary>
        public bool InHuntingGround => ResourceMap.Instance && ResourceMap.Instance.Has(ResourceType.Hayvan, transform.position);
        /// <summary>Meyve yalnız Meyve sahasında toplanır.</summary>
        public bool InFruitGround => ResourceMap.Instance && ResourceMap.Instance.Has(ResourceType.Meyve, transform.position);
        public bool CanHunt => State == PartyState.Bekliyor && BiomeTable.Passable(CurrentBiome) && InHuntingGround;
        /// <summary>Bulunulan yerde avcı başına günlük meyve sepeti (Meyve sahası dışında 0).</summary>
        public float FruitPerDayPerHunter => InFruitGround ? BiomeTable.FruitPerDay(CurrentBiome) : 0f;
        /// <summary>Bulunulan arazide avcı başına günlük domuz şansı. Avcılık her seviyede %10 artırır.</summary>
        public float BoarChancePerDay => BiomeTable.BoarChancePerDay(CurrentBiome) * (1f + 0.1f * skills.Level(SkillType.Avcilik));
        public string HuntDurationText => $"{huntHoursRange.x / 24f:0.#}-{huntHoursRange.y / 24f:0.#} gün";

        /// <summary>Lojistik: her seviye erzak tüketimini %3 azaltır (en çok %30).</summary>
        float LogisticsFactor => 1f - Mathf.Min(0.3f, skills.Level(SkillType.Lojistik) * 0.03f);

        public event Action<Settlement> ArrivedAtSettlement;
        public event Action StateChanged;

        List<Vector2> path;
        int pathIndex;
        int huntBoars;
        int huntBaskets;
        float huntFruitProgress;
        bool hungerWarned;

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            GameTime.Instance.HourPassed += OnHour;
            if (startSettlement)
            {
                transform.position = new Vector3(startSettlement.Position.x, startSettlement.Position.y, transform.position.z);
                CurrentSettlement = startSettlement;
            }
            UpdatePathLine();
        }

        void OnDestroy()
        {
            if (GameTime.Instance) GameTime.Instance.HourPassed -= OnHour;
            if (Instance == this) Instance = null;
        }

        /// <summary>Arazinin hız çarpanı. Yol bulma her seviyede zor arazi cezasının %5'ini siler (en çok %50).</summary>
        public float SpeedFactor(Biome b)
        {
            float m = BiomeTable.Speed(b);
            if (m <= 0f) return 0f;
            float reduce = Mathf.Min(0.5f, skills.Level(SkillType.YolBulma) * 0.05f);
            return m + (1f - m) * reduce;
        }

        // ---------------------------------------------------------------- Hareket

        public void MoveTo(Vector2 world) => BeginTravel(world, null);

        public void MoveTo(Settlement settlement) => BeginTravel(settlement.Position, settlement);

        void BeginTravel(Vector2 target, Settlement settlement)
        {
            if (State == PartyState.Avda) EndHunt(true);

            var found = BiomeMap.Instance.FindPath(transform.position, target);
            if (found == null || found.Count == 0)
            {
                MessageLog.Post("Oraya yol yok.");
                return;
            }

            path = found;
            pathIndex = 0;
            Destination = settlement;
            CurrentSettlement = null;
            SetState(PartyState.Yolda);
            UpdatePathLine();
        }

        public void Stop()
        {
            path = null;
            Destination = null;
            if (State == PartyState.Yolda) SetState(PartyState.Bekliyor);
            UpdatePathLine();
        }

        /// <summary>
        /// Dev modu: birliği bir noktaya ışınlar (yol ve av iptal olur). Yerleşim verilirse oraya varmış sayılır.
        /// </summary>
        public void TeleportTo(Vector2 world, Settlement settlement = null)
        {
            if (State == PartyState.Avda) EndHunt(true);
            path = null;
            Destination = null;
            transform.position = new Vector3(world.x, world.y, transform.position.z);
            CurrentSettlement = settlement;
            SetState(PartyState.Bekliyor);
            UpdatePathLine();
        }

        void Update()
        {
            var time = GameTime.Instance;
            if (!time || time.DeltaHours <= 0f) return;

            if (State == PartyState.Yolda)
            {
                Travel(time.DeltaHours);
            }
            else if (State == PartyState.Avda)
            {
                HuntHoursLeft -= time.DeltaHours;
                if (HuntHoursLeft <= 0f) EndHunt(false);
            }
        }

        void Travel(float hours)
        {
            float remaining = hours;
            int guard = 0;
            while (remaining > 1e-6f && path != null && pathIndex < path.Count && guard++ < 64)
            {
                Vector2 pos = transform.position;
                Vector2 target = path[pathIndex];
                float dist = Vector2.Distance(pos, target);
                if (dist < 0.001f)
                {
                    pathIndex++;
                    continue;
                }

                Biome biome = BiomeMap.Instance.GetBiome(pos);
                float speed = baseSpeed * SpeedFactor(biome);
                if (speed <= 0.01f) speed = baseSpeed * 0.5f; // kıyıda ya da köprü ucunda takılmasın

                // Arazi değişimini yakalamak için adımı küçük tut.
                float step = Mathf.Min(speed * remaining, dist, 0.25f);
                Vector2 next = Vector2.MoveTowards(pos, target, step);
                transform.position = new Vector3(next.x, next.y, transform.position.z);

                float usedHours = step / speed;
                remaining -= usedHours;

                // Zor arazide yol bulma daha hızlı gelişir.
                skills.AddXp(SkillType.YolBulma, step / Mathf.Max(0.2f, BiomeTable.Speed(biome)));
                skills.AddXp(SkillType.Lojistik, usedHours * 0.5f);

                if (step >= dist - 1e-4f) pathIndex++;
            }

            UpdatePathLine();
            if (path != null && pathIndex >= path.Count) Arrive();
        }

        void Arrive()
        {
            path = null;
            UpdatePathLine();
            var settlement = Destination;
            Destination = null;
            SetState(PartyState.Bekliyor);

            if (settlement)
            {
                CurrentSettlement = settlement;
                MessageLog.Post($"Varıldı: {settlement.DisplayName}");
                ArrivedAtSettlement?.Invoke(settlement);
            }
        }

        void UpdatePathLine()
        {
            if (!pathLine) return;
            if (path == null || pathIndex >= path.Count)
            {
                pathLine.positionCount = 0;
                return;
            }

            int n = path.Count - pathIndex + 1;
            pathLine.positionCount = n;
            pathLine.SetPosition(0, new Vector3(transform.position.x, transform.position.y, 0f));
            for (int i = 0; i < n - 1; i++)
            {
                Vector2 p = path[pathIndex + i];
                pathLine.SetPosition(i + 1, new Vector3(p.x, p.y, 0f));
            }
        }

        // ---------------------------------------------------------------- Erzak

        void OnHour()
        {
            float need = DailyNeed / 24f;
            if (carriedFood >= need)
            {
                carriedFood -= need;
                hungerWarned = false;
            }
            else
            {
                float missing = need - carriedFood;
                carriedFood = 0f;

                var village = Village.PlayerVillage;
                bool atVillage = village && State == PartyState.Bekliyor && CurrentSettlement == village.Settlement;
                if (atVillage && village.TakeFood(missing) >= missing - 1e-4f)
                {
                    hungerWarned = false;
                }
                else if (!hungerWarned)
                {
                    MessageLog.Post("Birliğin erzakı bitti! Adamlar aç.");
                    hungerWarned = true;
                }
            }

            if (State == PartyState.Avda) HuntHour();
        }

        /// <summary>Fazla erzakı köy deposuna bırakır; birlikte birkaç günlük pay kalır.</summary>
        public float UnloadToVillage(Village village, float keepDays)
        {
            float keep = members * foodPerPersonPerDay * keepDays;
            float amount = Mathf.Max(0f, carriedFood - keep);
            carriedFood -= amount;
            village.AddFood(amount);
            return amount;
        }

        public float LoadFromVillage(Village village, float days)
        {
            float taken = village.TakeFood(members * foodPerPersonPerDay * days);
            carriedFood += taken;
            return taken;
        }

        // ---------------------------------------------------------------- Av

        public void StartHunt()
        {
            if (!CanHunt) return;

            HuntHoursLeft = Random.Range(huntHoursRange.x, huntHoursRange.y);
            huntBoars = 0;
            huntBaskets = 0;
            huntFruitProgress = 0f;
            SetState(PartyState.Avda);
            MessageLog.Post($"{leaderName}, {members - 1} adamıyla ava çıktı. Arazi: {BiomeTable.Name(CurrentBiome)}, süre: yaklaşık {GameTime.FormatHours(HuntHoursLeft)}.");
        }

        public void StopHunt()
        {
            if (State == PartyState.Avda) EndHunt(true);
        }

        void HuntHour()
        {
            float chance = BoarChancePerDay / 24f;

            for (int i = 0; i < members; i++)
            {
                if (Random.value < chance)
                {
                    huntBoars++;
                    carriedFood += boarFood;
                    skills.AddXp(SkillType.Avcilik, 15f);
                    MessageLog.Post($"Bir domuz avlandı (+{boarFood} erzak).");
                }
            }

            huntFruitProgress += FruitPerDayPerHunter / 24f * members;
            while (huntFruitProgress >= 1f)
            {
                huntFruitProgress -= 1f;
                huntBaskets++;
                carriedFood += fruitBasketFood;
            }

            skills.AddXp(SkillType.Avcilik, 1.5f);
        }

        void EndHunt(bool interrupted)
        {
            HuntHoursLeft = 0f;
            SetState(PartyState.Bekliyor);
            int total = huntBoars * boarFood + huntBaskets * fruitBasketFood;
            string how = interrupted ? "yarıda bırakıldı" : "bitti";
            MessageLog.Post($"Av {how}: {huntBoars} domuz, {huntBaskets} sepet meyve. Toplam +{total} erzak.");
        }

        void SetState(PartyState state)
        {
            State = state;
            StateChanged?.Invoke();
        }
    }
}
