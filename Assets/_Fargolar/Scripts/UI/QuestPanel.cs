using System.Collections.Generic;
using System.Text;
using UnityEngine.UIElements;

namespace Fargolar
{
    /// <summary>Quest panel on the right (quest tracker): the current objectives as a bullet list.</summary>
    public class QuestPanel : HudPanel
    {
        protected override string Title => "Görevler";

        readonly List<ObjectiveGroup> groups = new List<ObjectiveGroup>();
        readonly StringBuilder sb = new StringBuilder();
        Label list;

        protected override void Build()
        {
            list = AddText();
        }

        protected override void Refresh()
        {
            Objectives.Collect(groups);
            sb.Clear();
            int open = 0;
            foreach (var group in groups)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append($"<b><color=#d9b870>{group.Title}</color></b>");
                foreach (var item in group.Items)
                {
                    sb.Append('\n').Append(Bullet(item.Text, item.Done, item.Detail));
                    if (!item.Done) open++;
                }
            }
            list.text = sb.Length > 0 ? sb.ToString() : "<color=#9c917e>Şu an görev yok.</color>";
            SetTitle(open > 0 ? $"Görevler ({open})" : "Görevler");
        }
    }
}
