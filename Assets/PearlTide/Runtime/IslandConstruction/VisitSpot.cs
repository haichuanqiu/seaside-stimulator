using UnityEngine;
using System.Collections.Generic;

namespace PearlTide.Presentation
{
    // Baked with the object. Guests only see what is currently present in the scene.
    public sealed class VisitSpot : MonoBehaviour
    {
        [SerializeField] string kind;
        static readonly HashSet<VisitSpot> live = new();
        public static bool InFrame(string target, Transform island, Camera camera)
        {
            foreach(var spot in live)
            {
                if(!spot || !spot.transform.IsChildOf(island) || !spot.Matches(target))continue;
                var point=spot.Nearest(camera.transform.position)+Vector3.up*.45f;
                var view=camera.WorldToViewportPoint(point);
                if(view.z<.2f || view.z>32 || view.x<.04f || view.x>.96f || view.y<.04f || view.y>.96f)continue;
                if(Physics.Linecast(camera.transform.position,point,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                    !hit.transform.IsChildOf(spot.transform) && Vector3.Distance(hit.point,point)>1.2f)continue;
                return true;
            }
            return false;
        }

        public static bool Exists(string target,Transform island)
        {
            foreach(var spot in live)
                if(spot && (!island || spot.transform.IsChildOf(island)) && spot.Matches(target))return true;
            return false;
        }

        WalkSeat DinnerSeat(Vector3 feet)
        {
            var table=GetComponentInChildren<SupperTable>();
            if(!table || !table.isActiveAndEnabled || !HasCandle(table.transform))return null;
            WalkSeat nearest=null;
            float distance=float.PositiveInfinity;
            foreach(var item in ResidentItem.Items)
            {
                if(item is not DiningChair chair || !chair || !chair.isActiveAndEnabled ||
                    chair.Reserved || SupperTable.Serving(chair)!=table) continue;
                float d=(chair.UsePosition-feet).sqrMagnitude;
                if(d<distance){nearest=chair;distance=d;}
            }
            return nearest;
        }

        static bool HasCandle(Transform table)
        {
            foreach(var spot in live)
            {
                if(!spot || spot.kind!="candle" || spot.gameObject.scene!=table.gameObject.scene)continue;
                var delta=Quaternion.Inverse(table.rotation)*(spot.transform.position-table.position);
                if(delta.y>.55f && delta.y<1.15f && Mathf.Abs(delta.x)<.85f && Mathf.Abs(delta.z)<.55f)return true;
            }
            return false;
        }

        public static VisitSpot Closest(string target,Vector3 feet,out float distance)
        {
            VisitSpot result=null;
            distance=9;
            foreach(var spot in live)
            {
                if(!spot || !spot.Matches(target))continue;
                float squared=(spot.Nearest(feet)-feet).sqrMagnitude;
                if(squared>distance)continue;
                distance=squared;
                result=spot;
            }
            return result;
        }
        void OnEnable() => live.Add(this);
        void OnDisable() => live.Remove(this);
        readonly List<HouseBlockView> blocks=new();
        readonly List<WalkSeat> seats=new();
        public WalkSeat ClosestSeat(Vector3 feet)
        {
            if(kind=="dinner")return DinnerSeat(feet);
            if(kind is "sunken" or "deck")return LoungeSeat(feet);
            if(kind is not ("restaurant-chair" or "sofa" or "net" or "hammock" or "swing"))return null;
            GetComponentsInChildren(false,seats);
            WalkSeat closest=null;
            float nearest=float.PositiveInfinity;
            foreach(var seat in seats)
            {
                if(!seat.isActiveAndEnabled || seat.Reserved)continue;
                float distance=(seat.UsePosition-feet).sqrMagnitude;
                if(distance>=nearest)continue;
                nearest=distance;
                closest=seat;
            }
            return closest;
        }
        // Surface attachments are siblings in the scene to avoid inheriting a
        // scaled deck transform. Check the real floor below each nearby seat.
        RuntimeCutSurface deck;
        WalkSeat LoungeSeat(Vector3 feet)
        {
            if(!deck)deck=GetComponentInChildren<RuntimeCutSurface>();
            if(!deck || (deck.transform.position-feet).sqrMagnitude>400)return null;
            deck.GetComponents(surfaces);
            WalkSeat best=null;
            float distance=9;
            foreach(var spot in live)
            {
                if(!spot || spot.kind!="sofa" || spot.gameObject.scene!=gameObject.scene)continue;
                spot.GetComponentsInChildren(false,seats);
                foreach(var seat in seats)
                {
                    if(!seat.isActiveAndEnabled || seat.Reserved)continue;
                    float d=(seat.UsePosition-feet).sqrMagnitude;
                    if(d>=distance)continue;
                    var ray=new Ray(seat.UsePosition+Vector3.up*.04f,Vector3.down);
                    foreach(var floor in surfaces)
                    {
                        if(!floor.enabled || floor.isTrigger || !floor.Raycast(ray,out var hit,.7f) || hit.normal.y<.8f)continue;
                        best=seat;distance=d;break;
                    }
                }
            }
            return best;
        }
        public WalkSlide Slide => GetComponentInChildren<WalkSlide>();

        internal static void Bind(GameObject root, string key)
        {
            string tag = key switch {
                "arrival-dock" => "pier",
                "restaurant-chair" => "restaurant-chair",
                "resort-candle" => "candle",
                "restaurant-table" or "resort-table" => "dinner",
                "ivory-sofa" or "lagoon-sofa" => "sofa",
                "sea-house" or "sea-house-open" or "starter-cottage" => "corner",
                "undersea-platform" => "sunken",
                "sea-platform" => "deck",
                "water-slide" => "slide",
                "overwater-hammock" => "net",
                "hammock" or "palm-hammock" => "hammock",
                "hanging-chair" => "swing",
                "climbing-bougainvillea" => "vine",
                _ => null
            };
            if(tag != null) root.AddComponent<VisitSpot>().kind=tag;
        }

        public bool Matches(string target)
        {
            if(!isActiveAndEnabled)return false;
            if(kind=="pier")return target is "sunset" or "whale" or "tuna" or "cover" or "photo";
            if(kind=="deck")return target=="sunken" && transform.position.y<-.05f;
            if(kind!=target)return false;
            if(kind=="dinner")return DinnerSeat(transform.position);
            if(kind is "restaurant-chair" or "sofa" or "net" or "hammock" or "swing")return ClosestSeat(transform.position);
            if(kind=="slide")return Slide && Slide.PathLength>0;
            if(kind=="vine"){
                var plant=GetComponentInChildren<ClimbingVine>();
                return plant && plant.growth && plant.growth.sharedMesh && plant.growth.sharedMesh.vertexCount>0;
            }
            if(kind!="corner")return true;
            GetComponentsInChildren(false,blocks);
            foreach(var a in blocks)foreach(var b in blocks)
            {
                if(a==b || a.terrace || b.terrace || a.floorIndex!=b.floorIndex)continue;
                var offset=a.transform.InverseTransformPoint(b.transform.position);
                float x=Mathf.Abs(offset.x),z=Mathf.Abs(offset.z);
                float w=(a.width+b.width)*.5f,d=(a.depth+b.depth)*.5f;
                if(x<=w+.1f && z<=d+.1f && x>Mathf.Abs(a.width-b.width)*.5f+.1f &&
                   z>Mathf.Abs(a.depth-b.depth)*.5f+.1f && (x<w-.1f || z<d-.1f))return true;
            }
            return false;
        }

        readonly List<Collider> surfaces=new();
        public Vector3 Nearest(Vector3 feet)
        {
            if(kind=="slide" && Slide)return Slide.UsePosition;
            var seat=ClosestSeat(feet);
            if(seat)return seat.UsePosition;
            var best=transform.position;
            if(kind is "pier" or "corner" or "deck" or "sunken")
            {
                GetComponentsInChildren(false,surfaces);
                foreach(var c in surfaces)
                {
                    if(!c.enabled || c.isTrigger)continue;
                    var point=c.bounds.ClosestPoint(feet);
                    if((point-feet).sqrMagnitude<(best-feet).sqrMagnitude)best=point;
                }
            }
            return best;
        }
    }
}
