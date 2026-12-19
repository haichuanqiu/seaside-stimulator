using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    public sealed class PoolItemView : MonoBehaviour, IBuildingItemViewPart, IBuildingItemSetup
    {
        CurvedPool pool;
        public void InitializeView(NodeView root) => pool = gameObject.AddComponent<CurvedPool>();
        public void ApplyItem(ItemNode item)
        {
            pool.Apply(item.Get<OutlinePart>()?.shape);
            pool.SetWaterLevel(item.RequirePart<PoolPart>().waterLevel);
        }
    }
}
