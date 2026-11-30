using System;
using UnityEngine;

namespace Fargolar
{
    /// <summary>
    /// Game time. Flows in real time; can be paused and sped up.
    /// Other systems read this frame's progress through <see cref="DeltaHours"/>.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameTime : MonoBehaviour
    {
        public static GameTime Instance { get; private set; }

        [Tooltip("Real seconds per game hour at 1x speed. 2.5 → 1 day = 60 s.")]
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

        /// <summary>Once per full game hour.</summary>
        public event Action HourPassed;
        /// <summary>When a new day starts; the parameter is the new day's number.</summary>
        public event Action<int> DayPassed;
        /// <summary>When the speed or pause state changes.</summary>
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

        /// <summary>Stops time while a menu is open. Every Push must be matched by a Pop.</summary>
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
