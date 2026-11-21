using UnityEngine;
using System.Collections.Generic;
using CoralBayNext.Model.Buildings;
namespace CoralBayNext.Presentation
{
    [DefaultExecutionOrder(100)]
    public sealed class HouseView:MonoBehaviour
    {
        readonly List<HouseVisualPart> parts=new List<HouseVisualPart>();
        readonly List<HouseVisualPart> removedParts=new List<HouseVisualPart>();
        readonly HashSet<Renderer> seenRenderers=new HashSet<Renderer>();
        readonly HashSet<Collider> seenColliders=new HashSet<Collider>();
        readonly List<Renderer> removedRenderers=new List<Renderer>();
        readonly List<Collider> removedColliders=new List<Collider>();
        readonly List<RuntimeNegativeSpace> fixtureSources=new List<RuntimeNegativeSpace>();
        readonly List<Renderer> sourceRenderers=new List<Renderer>();
        readonly List<Collider> sourceColliders=new List<Collider>();
        static readonly float[] roomSamples={-.35f,0f,.35f};
        int level=HouseFloorNode.OutdoorIndex;
        bool hideObstructingWalls=true;
        bool editingStructure;
        Camera viewCamera;
        readonly Dictionary<Renderer,bool> fixtureRenderers=new Dictionary<Renderer,bool>();
        readonly Dictionary<Collider,bool> fixtureColliders=new Dictionary<Collider,bool>();
        readonly Dictionary<HouseVisualPart,bool> initialVisibility=new Dictionary<HouseVisualPart,bool>();
        void Awake() => gameObject.AddComponent<HouseRoomConnectivity>();

        void CollectParts()
        {
            parts.Clear();GetComponentsInChildren(true,parts);
            var geometry=GetComponent<HouseRoomConnectivity>();
            parts.RemoveAll(part=>part&&geometry&&geometry.OwnsGeneratedObject(part.gameObject));
            removedParts.Clear();foreach(var entry in initialVisibility)if(!entry.Key)removedParts.Add(entry.Key);foreach(var key in removedParts)initialVisibility.Remove(key);
            foreach(var part in parts)if(part&&!initialVisibility.ContainsKey(part))initialVisibility[part]=part.gameObject.activeSelf;
        }
        bool previewUpperFloor;
        public void ShowLevel(int selectedLevel,Camera camera,bool hideWalls=true,bool previewUpper=false)
        {
            level=selectedLevel;viewCamera=camera;hideObstructingWalls=hideWalls;previewUpperFloor=previewUpper;RefreshVisibility();
        }
        // Run after the orbit camera, so orbiting immediately changes the front cutaway walls.
        public void SetStructureEditing(bool editing)
        {
            editingStructure = editing;
            var connectivity = GetComponent<HouseRoomConnectivity>();
            if (connectivity) connectivity.SetStructureEditing(editing);
            RefreshVisibility();
        }
        void LateUpdate(){if(level>=0||editingStructure)RefreshVisibility();}
        void RefreshVisibility()
        {
            CollectParts();
            var connectivity=GetComponent<HouseRoomConnectivity>();
            if(connectivity)connectivity.SetWallVisibility(level,hideObstructingWalls&&!editingStructure,previewUpperFloor);
            bool interior=level>=0;
            for(int i=0;i<parts.Count;i++)
            {
                var part=parts[i];if(!part)continue;
                bool visible=initialVisibility[part];
                if(interior&&!editingStructure)
                {
                    visible&=part.floorIndex<=level;
                }
                if(part.gameObject.activeSelf!=visible)part.gameObject.SetActive(visible);
            }
            RefreshFixtures(interior);
        }
        static bool BlocksRoomView(HouseVisualPart wall,Camera camera)
        {
            var room=wall.GetComponentInParent<HouseBlockView>();var box=wall.GetComponent<BoxCollider>();
            if(!room||!box)return false;
            var bounds=new Bounds(box.center,box.size);
            var origin=wall.transform.InverseTransformPoint(camera.transform.position);
            // Check several interior positions, not only the center: an offset or
            // rotated room can be partly obscured even when its center is visible.
            foreach(float x in roomSamples)foreach(float z in roomSamples)
            {
                var point=room.transform.TransformPoint(new Vector3(room.width*x,room.wallBase+room.wallHeight*.5f,room.depth*z));
                var delta=wall.transform.InverseTransformPoint(point)-origin;float distance=delta.magnitude;
                if(distance<.001f)continue;
                if(bounds.IntersectRay(new Ray(origin,delta/distance),out float hit)&&hit>.001f&&hit<distance-.001f)return true;
            }
            return false;
        }
        void RefreshFixtures(bool interior)
        {
            seenRenderers.Clear();seenColliders.Clear();fixtureSources.Clear();GetComponentsInChildren(true,fixtureSources);
            foreach(var source in fixtureSources)
            {
                if(!source||!source.volume)continue;
                // Horizontal cutters such as pools are not wall fixtures.
                if(Mathf.Abs(Vector3.Dot(source.volume.transform.forward,transform.up))>.5f)continue;
                HouseVisualPart wall=source.target?source.target.GetComponent<HouseVisualPart>():null;
                if(!wall||!wall.transform.IsChildOf(transform))wall=FindFixtureWall(source);
                bool show=!interior||!wall||wall.gameObject.activeSelf;
                sourceRenderers.Clear();source.GetComponentsInChildren(true,sourceRenderers);
                foreach(var renderer in sourceRenderers)
                {
                    seenRenderers.Add(renderer);if(!fixtureRenderers.ContainsKey(renderer))fixtureRenderers[renderer]=renderer.enabled;
                    renderer.enabled=fixtureRenderers[renderer]&&show;
                }
                sourceColliders.Clear();source.GetComponentsInChildren(true,sourceColliders);
                foreach(var collider in sourceColliders)
                {
                    if(collider.isTrigger)continue;seenColliders.Add(collider);if(!fixtureColliders.ContainsKey(collider))fixtureColliders[collider]=collider.enabled;
                    collider.enabled=fixtureColliders[collider]&&show;
                }
            }
            foreach(var entry in fixtureRenderers)if(entry.Key&&!seenRenderers.Contains(entry.Key))entry.Key.enabled=entry.Value;
            foreach(var entry in fixtureColliders)if(entry.Key&&!seenColliders.Contains(entry.Key))entry.Key.enabled=entry.Value;
            removedRenderers.Clear();foreach(var entry in fixtureRenderers)if(!entry.Key||!seenRenderers.Contains(entry.Key))removedRenderers.Add(entry.Key);foreach(var item in removedRenderers)fixtureRenderers.Remove(item);
            removedColliders.Clear();foreach(var entry in fixtureColliders)if(!entry.Key||!seenColliders.Contains(entry.Key))removedColliders.Add(entry.Key);foreach(var item in removedColliders)fixtureColliders.Remove(item);
        }
        HouseVisualPart FindFixtureWall(RuntimeNegativeSpace source)
        {
            HouseVisualPart best=null;float distance=float.PositiveInfinity;
            var center=source.volume.transform.TransformPoint(source.volume.center);var direction=source.volume.transform.forward.normalized;
            foreach(var part in parts)
            {
                if(!part||part.kind!=HouseVisualPartKind.Wall)continue;
                var normal=part.transform.TransformDirection(part.outwardNormal).normalized;
                if(Mathf.Abs(Vector3.Dot(normal,direction))<.99f)continue;
                var collider=part.GetComponent<BoxCollider>();if(!collider)continue;
                var local=part.transform.InverseTransformPoint(center)-collider.center;var half=collider.size*.5f;
                var outside=new Vector3(Mathf.Max(0,Mathf.Abs(local.x)-half.x),Mathf.Max(0,Mathf.Abs(local.y)-half.y),Mathf.Max(0,Mathf.Abs(local.z)-half.z));
                var delta=part.transform.TransformVector(outside);float score=delta.sqrMagnitude;
                if(score<distance){distance=score;best=part;}
            }
            return distance<4f?best:null;
        }
    }
}
