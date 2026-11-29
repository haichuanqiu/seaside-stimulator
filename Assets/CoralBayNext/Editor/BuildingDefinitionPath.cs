using System.Linq;

namespace CoralBayNext.Editor
{
    internal static class BuildingDefinitionPath
    {
        internal static string For(string id)
        {
            var folder = string.Concat(id.Split('-').Select(part => char.ToUpperInvariant(part[0]) + part.Substring(1)));
            return $"Assets/CoralBayNext/Runtime/SpecialItems/{folder}/{id}.asset";
        }
    }
}
