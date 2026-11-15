using UnityEngine;
using System.Collections.Generic;
using CoralBayNext.Model.Buildings;
namespace CoralBayNext.Presentation
{
    [DefaultExecutionOrder(100)]
    public sealed class HouseView:MonoBehaviour
    {
        HouseVisualPart[] parts;
        bool[] authoredActive;
        int level=HouseFloorNode.OutdoorIndex;
        Camera viewCamera;
        readonly Dictionary<Renderer,bool> fixtureRenderers=new Dictionary<Renderer,bool>();
        readonly Dictionary<Collider,bool> fixtureColliders=new Dictionary<Collider,bool>();
        public void Initialize(HouseDefinition definition)
        {
            var visual=Instantiate(definition.prefab,transform,false);
            parts=visual.GetComponentsInChildren<HouseVisualPart>(true);
            authoredActive=new bool[parts.Length];
            foreach(var part in parts)
                if(part.kind==HouseVisualPartKind.Wall&&part.GetComponent<MeshFilter>()&&part.GetComponent<BoxCollider>())
                {
                    var surface=part.GetComponent<RuntimeCutSurface>();
                    if(!surface)surface=part.gameObject.AddComponent<RuntimeCutSurface>();
                    surface.axis=Mathf.Abs(part.outwardNormal.x)>.5f?CutAxis.X:CutAxis.Z;
                }
            for(int i=0;i<parts.Length;i++)authoredActive[i]=parts[i].gameObject.activeSelf;
        }
        public void ShowLevel(int selectedLevel,Camera camera)
        {
            level=selectedLevel;viewCamera=camera;RefreshVisibility();
        }
        // Run after the orbit camera, so orbiting immediately changes the front cutaway walls.
        void LateUpdate(){if(level>=0)RefreshVisibility();}
        void RefreshVisibility()
        {
            if(parts==null)return;
            bool interior=level>=0;
            for(int i=0;i<parts.Length;i++)
            {
                var part=parts[i];if(!part)continue;
                bool visible=authoredActive[i];
                if(interior)
                {
                    visible&=part.kind!=HouseVisualPartKind.Roof&&part.floorIndex<=level;
                    if(visible&&part.kind==HouseVisualPartKind.Wall&&viewCamera)
                    {
                        // Same facing-plane test as CoralAtelier: remove camera-facing walls.
                        var normal=part.transform.TransformDirection(part.outwardNormal).normalized;
                        visible=Vector3.Dot(normal,viewCamera.transform.position-part.transform.position)<=.2f;
                    }
                }
                if(part.gameObject.activeSelf!=visible)part.gameObject.SetActive(visible);
            }
            RefreshFixtures(interior);
        }
        void RefreshFixtures(bool interior)
        {
            var seenRenderers=new HashSet<Renderer>();var seenColliders=new HashSet<Collider>();
            foreach(var source in GetComponentsInChildren<RuntimeNegativeSpace>(true))
            {
                if(!source||!source.volume)continue;
                // Horizontal cutters such as pools are not wall fixtures.
                if(Mathf.Abs(Vector3.Dot(source.volume.transform.forward,transform.up))>.5f)continue;
                HouseVisualPart wall=source.target?source.target.GetComponent<HouseVisualPart>():null;
                if(!wall||!wall.transform.IsChildOf(transform))wall=FindFixtureWall(source);
                bool show=!interior||!wall||wall.gameObject.activeSelf;
                foreach(var renderer in source.GetComponentsInChildren<Renderer>(true))
                {
                    seenRenderers.Add(renderer);if(!fixtureRenderers.ContainsKey(renderer))fixtureRenderers[renderer]=renderer.enabled;
                    renderer.enabled=fixtureRenderers[renderer]&&show;
                }
                foreach(var collider in source.GetComponentsInChildren<Collider>(true))
                {
                    if(collider.isTrigger)continue;seenColliders.Add(collider);if(!fixtureColliders.ContainsKey(collider))fixtureColliders[collider]=collider.enabled;
                    collider.enabled=fixtureColliders[collider]&&show;
                }
            }
            foreach(var entry in fixtureRenderers)if(entry.Key&&!seenRenderers.Contains(entry.Key))entry.Key.enabled=entry.Value;
            foreach(var entry in fixtureColliders)if(entry.Key&&!seenColliders.Contains(entry.Key))entry.Key.enabled=entry.Value;
            var removedRenderers=new List<Renderer>();foreach(var entry in fixtureRenderers)if(!entry.Key||!seenRenderers.Contains(entry.Key))removedRenderers.Add(entry.Key);foreach(var item in removedRenderers)fixtureRenderers.Remove(item);
            var removedColliders=new List<Collider>();foreach(var entry in fixtureColliders)if(!entry.Key||!seenColliders.Contains(entry.Key))removedColliders.Add(entry.Key);foreach(var item in removedColliders)fixtureColliders.Remove(item);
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
