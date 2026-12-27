using System;
namespace PearlResort
{
    [Serializable] public sealed class OpeningQuest
    {
        public enum Stage { Offered, Active, Ready, Completed }
        [UnityEngine.SerializeField] Stage stage;
        public Stage Status=>stage;
        public bool Completed=>stage==Stage.Completed;
        public static System.Collections.Generic.IReadOnlyList<Kind> RequiredBuildings { get; } =
            Array.AsReadOnly(new[] { Kind.Lobby, Kind.Pier, Kind.Room });
        public static string Label(Kind kind)=>kind switch
        {
            Kind.Pier=>"接驳码头",Kind.Lobby=>"接待中心",Kind.Room=>"水上别墅",_=>throw new ArgumentOutOfRangeException(nameof(kind))
        };

        public static OpeningQuest ForCreativeMode() => new OpeningQuest { stage=Stage.Completed };

        public bool Accept()
        {
            if(stage!=Stage.Offered)return false;
            stage=Stage.Active;
            return true;
        }
        public int Inspect(Func<Kind,bool> ready)
        {
            if(stage==Stage.Offered)return 0;
            if(stage==Stage.Completed)return RequiredBuildings.Count;
            int count=0;
            foreach(var kind in RequiredBuildings)if(ready(kind))count++;
            stage=count==RequiredBuildings.Count?Stage.Ready:Stage.Active;
            return count;
        }
        public bool Confirm()
        {
            if(stage!=Stage.Ready)return false;
            stage=Stage.Completed;
            return true;
        }
    }
}
