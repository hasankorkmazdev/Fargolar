using System.Collections.Generic;

namespace Fargolar
{
    /// <summary>One item in the quest panel.</summary>
    public struct Objective
    {
        public string Text;
        public string Detail;
        public bool Done;
    }

    /// <summary>Items grouped under a heading in the quest panel (e.g. "Aşama 1: Hayatta kalma").</summary>
    public class ObjectiveGroup
    {
        public string Title;
        public readonly List<Objective> Items = new List<Objective>();
    }

    /// <summary>
    /// Collects the player's current objectives. There is no quest system yet; for now the village's development stage
    /// and needs (GDD: Köy İhtiyaçları) are shown as objectives. New objective sources are added here.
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
