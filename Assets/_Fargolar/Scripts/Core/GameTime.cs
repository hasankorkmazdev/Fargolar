using System;
using UnityEngine;

namespace Fargolar
{
    /// <summary>
    /// Oyun zamanı. Gerçek zamanlı akar; duraklatılabilir ve hızlandırılabilir.
    /// Diğer sistemler bu karedeki ilerlemeyi <see cref="DeltaHours"/> ile okur.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameTime : MonoBehaviour
    {
        public static GameTime Instance { get; private set; }

        [Tooltip("1x hızda bir oyun saati kaç gerçek saniye sürer. 2.5 → 1 gün = 60 sn.")]
        [SerializeField] float realSecondsPerHour = 2.5f;
        [SerializeField] float[] speeds = { 1f, 3f, 8f };
        [SerializeField] float startHour = 8f;

        public double TotalHours { get; private set; }
        public float DeltaHours { get; private set; }
        public int SpeedIndex { get; private set; }
        public bool UserPaused { get; private set; }
        public bool IsPaused => UserPaused || modalPauses > 0;
        public int SpeedCount => speeds.Length;

        public int Day => (int)(TotalHours / 24.0) + 1;
        public int Hour => (int)(TotalHours % 24.0);
        public int Minute => (int)(TotalHours * 60.0 % 60.0);
        public string ClockText => $"Gün {Day} · {Hour:00}:{Minute:00}";

        /// <summary>Her tam oyun saatinde bir kez.</summary>
        public event Action HourPassed;
        /// <summary>Yeni gün başladığında; parametre yeni günün numarası.</summary>
        public event Action<int> DayPassed;
        /// <summary>Hız veya duraklama değiştiğinde.</summary>
        public event Action Changed;

        int modalPauses;

        void Awake()
        {
            Instance = this;
            TotalHours = startHour;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (IsPaused)
            {
                DeltaHours = 0f;
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            DeltaHours = dt / realSecondsPerHour * speeds[SpeedIndex];

            double before = TotalHours;
            TotalHours += DeltaHours;

            long firstHour = (long)Math.Floor(before) + 1;
            long lastHour = (long)Math.Floor(TotalHours);
            for (long h = firstHour; h <= lastHour; h++)
            {
                HourPassed?.Invoke();
                if (h % 24 == 0) DayPassed?.Invoke((int)(h / 24) + 1);
            }
        }

        public string SpeedLabel(int index) => $"{speeds[index]:0}x";

        public void SetSpeed(int index)
        {
            SpeedIndex = Mathf.Clamp(index, 0, speeds.Length - 1);
            UserPaused = false;
            Changed?.Invoke();
        }

        public void TogglePause()
        {
            UserPaused = !UserPaused;
            Changed?.Invoke();
        }

        /// <summary>Menü açıkken zamanı durdurur. Her Push için bir Pop çağrılmalı.</summary>
        public void PushModalPause()
        {
            modalPauses++;
            Changed?.Invoke();
        }

        public void PopModalPause()
        {
            modalPauses = Mathf.Max(0, modalPauses - 1);
            Changed?.Invoke();
        }

        public static string FormatHours(float hours) =>
            hours >= 24f ? $"{hours / 24f:0.#} gün" : $"{Mathf.CeilToInt(hours)} saat";
    }
}
