using System.Text;
using TMPro;

namespace Fargolar
{
    /// <summary>Birlik liderinin yetenekleri ve ilerlemesi (K).</summary>
    public class SkillsWindow : UiWindow
    {
        TextMeshProUGUI skillsText;

        protected override void Build()
        {
            var content = AddContent();
            UiKit.Text(content, "Sencer'in yetenekleri", 36f, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            var hint = UiKit.Text(content, "Yetenekler kullandıkça artar.  ·  F3: dev modu (imleçte koordinat)", 22f,
                TextAlignmentOptions.TopLeft, FontStyles.Italic);
            hint.color = UiKit.MutedTextColor;
            skillsText = UiKit.Text(content, "", 24f);
            UiKit.Button(content, "Kapat", Close);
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
            skillsText.text = sb.ToString().TrimEnd();
        }
    }
}
