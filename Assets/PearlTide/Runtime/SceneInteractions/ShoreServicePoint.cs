using System.Collections.Generic;
using UnityEngine;

namespace PearlTide.Presentation
{
    [DisallowMultipleComponent]
    public sealed class ShoreServicePoint : MonoBehaviour
    {
        [SerializeField] string identity;
        [SerializeField] ShoreRole role;
        [SerializeField] Transform destination;
        [SerializeField] Vector3 localOffset;
        [SerializeField] bool bed;
        [SerializeField] ShoreServicePoint room;
        public bool IsBed=>bed;
        public ShoreServicePoint Room { get=>room; set=>room=value; }
        void Reset()=>identity=System.Guid.NewGuid().ToString("N");
        public void Bind(string id, ShoreRole service, Vector3 offset)
        {
            identity=id;
            role=service;
            localOffset=offset;
        }
        public void BindBed(string id){ identity=id; bed=true; }
        Vector3 Target=>destination?destination.position:transform.TransformPoint(localOffset);

        public static string ServiceKey(string identity)=>"service:"+identity;

        // Collect only enabled services on this island at the handoff, never on each frame.
        public static ShoreService[] Collect(GameObject island)
        {
            var points=island.GetComponentsInChildren<ShoreServicePoint>();
            var beds=new Dictionary<ShoreServicePoint,Vector3>();
            foreach(var p in points)
                if(p.enabled && p.bed && p.room)beds.TryAdd(p.room,p.Target);
            var result=new List<ShoreService>();
            var seen=new HashSet<string>();
            foreach(var p in points)
            {
                if(!p.enabled || p.bed || string.IsNullOrEmpty(p.identity) || !seen.Add(p.identity))continue;
                bool sleeping=beds.TryGetValue(p,out var bedTarget);
                if(p.role==ShoreRole.Suite && !sleeping && !p.destination)continue;
                var at=p.transform.position+Vector3.up*(p.role==ShoreRole.Pier?1.14f:.26f);
                var target=sleeping && (p.role==ShoreRole.Suite || p.role==ShoreRole.Home)?bedTarget:p.Target;
                result.Add(new ShoreService(p.role,ServiceKey(p.identity),at,p.transform.eulerAngles.y,target));
            }
            return result.ToArray();
        }
    }
}
