using System.Collections.Generic;

namespace Fargolar
{
    /// <summary>Görev panelindeki bir madde.</summary>
    public struct Objective
    {
        public string Text;
        public string Detail;
        public bool Done;
    }

    /// <summary>Görev panelinde başlık altında toplanan maddeler (ör. "Aşama 1: Hayatta kalma").</summary>
    public class ObjectiveGroup
    {
        public string Title;
        public readonly List<Objective> Items = new List<Objective>();
    }

    /// <summary>
    /// Oyuncunun o anki görevlerini toplar. Görev sistemi henüz yok; şimdilik köyün gelişim aşaması ve
    /// ihtiyaçları (GDD: Köy İhtiyaçları) görev olarak gösterilir. Yeni görev kaynakları buraya eklenir.
    /// </summary>
    public static class Objectives
    {
        public static void Collect(List<ObjectiveGroup> into)
        {
            into.Clear();

            var village = Village.PlayerVillage;
            if (village)
            {
                var stage = new ObjectiveGroup { Title = "Aşama " + village.StageName };
                foreach (var need in village.SurvivalNeeds())
                    stage.Items.Add(new Objective { Text = need.Name, Detail = need.Status, Done = need.Met });
                into.Add(stage);
            }
        }
    }
}
