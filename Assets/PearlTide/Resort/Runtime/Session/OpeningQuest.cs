using System;
namespace PearlResort
{
    [Serializable] public sealed class OpeningQuest
    {
        public enum Stage { Offered, Active, Ready, Completed }
        [UnityEngine.SerializeField] Stage stage;
        public Stage Status=>stage;
        public bool Completed=>stage==Stage.Completed;
        internal static readonly Kind[] RequiredBuildings={Kind.Pier,Kind.Lobby,Kind.Room};
        public bool Accept()
        {
            if(stage!=Stage.Offered)return false;
            stage=Stage.Active;
            return true;
        }
        internal int Inspect(Facilities world)
        {
            if(stage==Stage.Offered)return 0;
            if(stage==Stage.Completed)return RequiredBuildings.Length;
            int count=0;
            foreach(var kind in RequiredBuildings)if(world.Ready(kind))count++;
            stage=count==RequiredBuildings.Length?Stage.Ready:Stage.Active;
            return count;
        }
        public bool Confirm()
        {
            if(stage!=Stage.Ready)return false;
            stage=Stage.Completed;
            return true;
        }
    }

    internal static class IslandUpgrade
    {
        public const int Cost=15;
        public static int Shortfall(Island island)=>Math.Max(0,Cost-island.Conches);
        public static bool Eligible(Island island)=>island.Level==1&&island.opening.Completed
            &&Shortfall(island)<=island.journal.Available;
        public static bool Confirm(Island island,int authorized)
        {
            if(!Eligible(island)||authorized!=Shortfall(island))return false;
            if(authorized>0&&!island.journal.Assign(island,authorized))return false;
            island.level=2;
            return true;
        }
    }
}