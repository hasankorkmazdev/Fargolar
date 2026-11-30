using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Fargolar
{
    public enum PartyState
    {
        Idle,
        Traveling,
        Hunting,
    }

    /// <summary>
    /// The player's party (Sencer and his men). Walks on the map, hunts, carries food.
    /// Speed depends on the terrain and the Pathfinding skill.
    /// </summary>
    public class Party : MonoBehaviour
    {
        public static Party Instance { get; private set; }

        [SerializeField] string leaderName = "Sencer";
        [Tooltip("Sencer + 2 men (GDD: hunting quest).")]
        [SerializeField] int members = 3;
        [Tooltip("Food carried by the party.")]
        [SerializeField] float carriedFood = 9f;
        [SerializeField] float foodPerPersonPerDay = 1f;
        [Tooltip("World units traveled per hour on plains.")]
        [SerializeField] float baseSpeed = 1.6f;
        [SerializeField] Settlement startSettlement;
        [SerializeField] LineRenderer pathLine;
        [SerializeField] SkillSet skills = new SkillSet();

        [Header("Hunting")]
        [Tooltip("Hunt duration (game hours). GDD: 1-2 days.")]
        [SerializeField] Vector2 huntHoursRange = new Vector2(24f, 48f);
        [Tooltip("GDD: boar = 80 food.")]
        [SerializeField] int boarFood = 80;
        [Tooltip("GDD: 1 basket of fruit = 1 food.")]
        [SerializeField] int fruitBasketFood = 1;

        public string LeaderName => leaderName;
        public int Members => members;
        public float CarriedFood => carriedFood;
        public SkillSet Skills => skills;
        public PartyState State { get; private set; }
        public Settlement CurrentSettlement { get; private set; }
        public Settlement Destination { get; private set; }
        public float HuntHoursLeft { get; private set; }
        /// <summary>Points of the current path (null when not traveling).</summary>
        public IReadOnlyList<Vector2> CurrentPath => path;

        public Biome CurrentBiome => BiomeMap.Instance ? BiomeMap.Instance.GetBiome(transform.position) : Biome.Plains;
        public float DailyNeed => members * foodPerPersonPerDay * LogisticsFactor;
        /// <summary>Hunting is only possible in a Wildlife field (ResourceMap, painted by hand).</summary>
        public bool InHuntingGround => ResourceMap.Instance && ResourceMap.Instance.Has(ResourceType.Wildlife, transform.position);
        /// <summary>Fruit is only gathered in a Fruit field.</summary>
        public bool InFruitGround => ResourceMap.Instance && ResourceMap.Instance.Has(ResourceType.Fruit, transform.position);
        public bool CanHunt => State == PartyState.Idle && BiomeTable.Passable(CurrentBiome) && InHuntingGround;
        /// <summary>Baskets of fruit per hunter per day at the current location (0 outside a Fruit field).</summary>
        public float FruitPerDayPerHunter => InFruitGround ? BiomeTable.FruitPerDay(CurrentBiome) : 0f;
        /// <summary>Daily boar chance per hunter on the current terrain. Each Hunting level raises it by 10%.</summary>
        public float BoarChancePerDay => BiomeTable.BoarChancePerDay(CurrentBiome) * (1f + 0.1f * skills.Level(SkillType.Hunting));
        public string HuntDurationText => $"{huntHoursRange.x / 24f:0.#}-{huntHoursRange.y / 24f:0.#} gün";

        /// <summary>Logistics: each level cuts food consumption by 3% (at most 30%).</summary>
        float LogisticsFactor => 1f - Mathf.Min(0.3f, skills.Level(SkillType.Logistics) * 0.03f);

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

        /// <summary>Terrain speed multiplier. Each Pathfinding level removes 5% of the rough-terrain penalty (at most 50%).</summary>
        public float SpeedFactor(Biome b)
        {
            float m = BiomeTable.Speed(b);
            if (m <= 0f) return 0f;
            float reduce = Mathf.Min(0.5f, skills.Level(SkillType.Pathfinding) * 0.05f);
            return m + (1f - m) * reduce;
        }

        // ---------------------------------------------------------------- Movement

        public void MoveTo(Vector2 world) => BeginTravel(world, null);

        public void MoveTo(Settlement settlement) => BeginTravel(settlement.Position, settlement);

        void BeginTravel(Vector2 target, Settlement settlement)
        {
            if (State == PartyState.Hunting) EndHunt(true);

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
            SetState(PartyState.Traveling);
            UpdatePathLine();
        }

        public void Stop()
        {
            path = null;
            Destination = null;
            if (State == PartyState.Traveling) SetState(PartyState.Idle);
            UpdatePathLine();
        }

        /// <summary>
        /// Dev mode: teleports the party to a point (cancels any path and hunt).
        /// If a settlement is given, the party counts as having arrived there.
        /// </summary>
        public void TeleportTo(Vector2 world, Settlement settlement = null)
        {
            if (State == PartyState.Hunting) EndHunt(true);
            path = null;
            Destination = null;
            transform.position = new Vector3(world.x, world.y, transform.position.z);
            CurrentSettlement = settlement;
            SetState(PartyState.Idle);
            UpdatePathLine();
        }

        void Update()
        {
            var time = GameTime.Instance;
            if (!time || time.DeltaHours <= 0f) return;

            if (State == PartyState.Traveling)
            {
                Travel(time.DeltaHours);
            }
            else if (State == PartyState.Hunting)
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
                if (speed <= 0.01f) speed = baseSpeed * 0.5f; // so it does not get stuck on the shore or at a bridge end

                // Keep the step small so terrain changes are caught.
                float step = Mathf.Min(speed * remaining, dist, 0.25f);
                Vector2 next = Vector2.MoveTowards(pos, target, step);
                transform.position = new Vector3(next.x, next.y, transform.position.z);

                float usedHours = step / speed;
                remaining -= usedHours;

                // Pathfinding improves faster on rough terrain.
                skills.AddXp(SkillType.Pathfinding, step / Mathf.Max(0.2f, BiomeTable.Speed(biome)));
                skills.AddXp(SkillType.Logistics, usedHours * 0.5f);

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
            SetState(PartyState.Idle);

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

        // ---------------------------------------------------------------- Food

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
                bool atVillage = village && State == PartyState.Idle && CurrentSettlement == village.Settlement;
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

            if (State == PartyState.Hunting) HuntHour();
        }

        /// <summary>Drops surplus food into the village store; the party keeps a few days' worth.</summary>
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

        // ---------------------------------------------------------------- Hunting

        public void StartHunt()
        {
            if (!CanHunt) return;

            HuntHoursLeft = Random.Range(huntHoursRange.x, huntHoursRange.y);
            huntBoars = 0;
            huntBaskets = 0;
            huntFruitProgress = 0f;
            SetState(PartyState.Hunting);
            MessageLog.Post($"{leaderName}, {members - 1} adamıyla ava çıktı. Arazi: {BiomeTable.Name(CurrentBiome)}, süre: yaklaşık {GameTime.FormatHours(HuntHoursLeft)}.");
        }

        public void StopHunt()
        {
            if (State == PartyState.Hunting) EndHunt(true);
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
                    skills.AddXp(SkillType.Hunting, 15f);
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

            skills.AddXp(SkillType.Hunting, 1.5f);
        }

        void EndHunt(bool interrupted)
        {
            HuntHoursLeft = 0f;
            SetState(PartyState.Idle);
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
