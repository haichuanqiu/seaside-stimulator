using System;
using System.Collections.Generic;
using System.Linq;

namespace PearlResort
{
    // The task page, map and upgrade command all read the same live objectives.
    internal readonly struct UpgradeGoal
    {
        public readonly string title, detail, visit;
        public readonly bool complete;
        public UpgradeGoal(string title,bool complete,string detail="",string visit=null)
        {
            this.title=title;
            this.complete=complete;
            this.detail=detail;
            this.visit=visit;
        }
    }

    internal static class IslandUpgrade
    {
        public static bool Flower(Island island) => island.season.flower;
        public static bool Coral(Island island) => island.reef.planted;
        public static int Target(Island island) => island.Level >= 8 ? 0 : SeasonCatalog.Current.sales[island.Level - 1];

        public static IEnumerable<UpgradeGoal> Tasks(Island island)
        {
            if(island.Level>=8)yield break;
            if(island.Level==1)
            {
                bool opened=island.opening.Completed;
                yield return new UpgradeGoal("完成开业验收",opened && island.facilities?.Available==true,
                    opened?"保持码头、接待中心和客房可用":"接待中心、接驳码头、带床客房");
                yield return new UpgradeGoal("种下一株花苗",Flower(island),"从背包拿出花苗，在沙地种下");
                yield return new UpgradeGoal("种下第一株珊瑚",Coral(island),"潜水放置育苗架，往空位插入珊瑚苗");
                yield break;
            }
            foreach(var offer in SeasonCatalog.Current.guests)
            {
                if(!offer.requiredForUpgrade || offer.level!=island.Level)continue;
                var guest=island.bookings.Find(b=>b.visit==offer.id && b.phase!=Stay.Empty && b.phase!=Stay.Leaving);
                yield return new UpgradeGoal(offer.name+" · "+offer.title,island.season.completed.Contains(offer.id),
                    guest==null?"预约客人":guest.request?"已接取":guest.phase==Stay.InRoom?"找客人交谈":"已预约",offer.id);
            }
        }

        public static int Remaining(Island island)=>Tasks(island).Count(task=>!task.complete);
        public static bool Eligible(Island island)
        {
            if(island.Level>=8 || !island.opening.Completed || island.season.sales<Target(island))return false;
            int count=0;
            foreach(var task in Tasks(island))
            {
                if(!task.complete)return false;
                count++;
            }
            return count>0;
        }
        public static bool Confirm(Island island,int expected)
        {
            if(island.Level!=expected || !Eligible(island))return false;
            island.level=expected+1;
            return true;
        }
    }
}
