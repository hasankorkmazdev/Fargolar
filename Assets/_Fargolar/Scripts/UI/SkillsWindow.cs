using System.Text;
using UnityEngine.UIElements;

namespace Fargolar
{
    /// <summary>Birlik liderinin yetenekleri ve ilerlemesi (K). Yapı UI/Arayuz.uxml'de ("yetenekler").</summary>
    public class SkillsWindow : UiWindow
    {
        readonly Label list;

        public SkillsWindow(VisualElement root) : base(root)
        {
            list = root.Need<Label>("yetenekler-liste");
            root.Need<Button>("yetenekler-kapat").clicked += Close;
        }

        protected internal override void OnOpened() => Refresh();

        public void Refresh()
        {
            var p = Party.Instance;
            if (!p) return;

            var sb = new StringBuilder();
            for (int i = 0; i < SkillInfo.Count; i++)
            {
                var t = (SkillType)i;
                int level = p.Skills.Level(t);
                float xp = p.Skills.Xp(t);
                string progress = level >= SkillInfo.MaxLevel ? "en yüksek" : $"{xp:0}/{SkillInfo.XpForLevel(level + 1):0}";
                string note = SkillInfo.IsImplemented(t) ? "" : " · <i>henüz etkisi yok</i>";
                sb.AppendLine($"<b>{SkillInfo.Name(t)}</b>  Sv {level}  <color=#c8b88a>({progress})</color>");
                sb.AppendLine($"<size=80%><color=#bdb4a2>{SkillInfo.Group(t)} · {SkillInfo.Description(t)}{note}</color></size>");
            }
            list.text = sb.ToString().TrimEnd();
        }
    }
}
