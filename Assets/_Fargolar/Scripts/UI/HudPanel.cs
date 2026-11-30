using UnityEngine.UIElements;

namespace Fargolar
{
    /// <summary>
    /// Semi-transparent info panel that stays on the screen edge (HUD panel): quests, later tracked parties,
    /// events, etc. Unlike windows (<see cref="UiWindow"/>) it does not pause the game, is not on the stack and
    /// does not close with Esc. Built with <see cref="HudColumn.Add{T}"/>; panels in the same column stack vertically.
    /// Clicking the title collapses/expands the panel. Template is UI/Templates/HudPanel.uxml; a subclass builds its
    /// content in <see cref="Build"/> and updates it in <see cref="Refresh"/>.
    /// </summary>
    public abstract class HudPanel
    {
        protected abstract string Title { get; }
        /// <summary>How often <see cref="Refresh"/> is called, in milliseconds (real time). 0: manual only.</summary>
        protected virtual long RefreshIntervalMs => 250;

        public VisualElement Root { get; private set; }
        /// <summary>Area the content is built in: vertical layout with padding.</summary>
        protected VisualElement Body { get; private set; }
        public bool Collapsed { get; private set; }

        Label titleLabel;
        string customTitle;

        internal void Setup(VisualElement root)
        {
            Root = root;
            titleLabel = root.Need<Label>("title");
            Body = root.Need("body");
            root.Need("header").RegisterCallback<ClickEvent>(_ => SetCollapsed(!Collapsed));

            Build();
            UpdateTitle();
            Refresh();
            // UI Toolkit's scheduler: runs as long as the panel is in the UI (no MonoBehaviour.Update needed).
            if (RefreshIntervalMs > 0)
                root.schedule.Execute(() => { if (!Collapsed) Refresh(); }).Every(RefreshIntervalMs);
        }

        protected abstract void Build();
        protected virtual void Refresh() { }

        /// <summary>Updates the content immediately (can be called from an event when the data changes).</summary>
        public void RefreshNow() => Refresh();

        public void SetCollapsed(bool collapsed)
        {
            Collapsed = collapsed;
            Body.Show(!collapsed);
            UpdateTitle();
        }

        /// <summary>Changes the title (e.g. to add a count).</summary>
        protected void SetTitle(string text)
        {
            customTitle = text;
            UpdateTitle();
        }

        void UpdateTitle()
        {
            string marker = Collapsed ? "+" : "–";
            titleLabel.text = $"{customTitle ?? Title}  <color=#9c917e>{marker}</color>";
        }

        // ---------------------------------------------------------------- Content helpers

        /// <summary>Label for panel text.</summary>
        protected Label AddText() => UiKit.Label(Body, "", "hud-panel__text");

        /// <summary>
        /// "• item" line. When a long line wraps, the next line continues aligned with the text (hanging indent).
        /// A completed item looks faded and struck through.
        /// </summary>
        public static string Bullet(string text, bool done = false, string detail = null)
        {
            string body = done ? $"<color=#a9a190><s>{text}</s></color>" : text;
            if (!string.IsNullOrEmpty(detail))
                body += $"\n<size=85%><color=#cbc1ad>{detail}</color></size>";
            return $"•<indent=1em>{body}</indent>";
        }
    }

    /// <summary>
    /// HUD panel column on one edge of the screen ("right-column" in the UXML). Panels stack vertically in the order
    /// they are added; the column grows with its content.
    /// </summary>
    public class HudColumn
    {
        readonly VisualElement column;
        readonly VisualTreeAsset template;

        public HudColumn(VisualElement column, VisualTreeAsset template)
        {
            this.column = column;
            this.template = template;
        }

        public T Add<T>() where T : HudPanel, new()
        {
            var panel = new T();
            panel.Setup(UiKit.Clone(template, column));
            return panel;
        }
    }
}
