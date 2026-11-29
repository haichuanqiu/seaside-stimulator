using UnityEngine;

namespace CoralBayNext.Presentation
{
    public static class InspirationItemCommit
    {
        public static void Confirm(this InspirationSave save,string id,Texture2D photo,Pose camera,
            IslandItemPlacement? placement,IIslandItemWriter items)
        {
            save.Confirm(id,photo,camera,placement.HasValue
                ? (instance,attachment) => items.SaveItem(instance,placement.Value,attachment) : null);
        }
    }
}
