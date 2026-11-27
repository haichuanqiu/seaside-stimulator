using UnityEngine;

namespace CoralBayNext.Presentation
{
    internal static class IslandUIFont
    {
        static Font display;
        internal static Font Display => display ? display : display = Font.CreateDynamicFontFromOSFont(
            new[] { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Noto Sans SC", "Arial" }, 20);
    }
}
