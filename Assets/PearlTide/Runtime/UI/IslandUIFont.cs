using UnityEngine;

namespace PearlTide.Presentation
{
    public static class IslandUIFont
    {
        static Font display;
        public static Font Display => display ? display : display = Load();
        static Font Load()
        {
            var bundled=Resources.Load<Font>("PearlTide/IslandChinese");
            if(bundled)return bundled;
            return Font.CreateDynamicFontFromOSFont(
            new[] { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Noto Sans SC", "Arial" }, 20);
        }
    }
}
