using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlTide.Presentation
{
    // The node and its attachment points stay in place; only the timber below the top is fitted.
    public sealed class GroundedPosts : MonoBehaviour
    {
        struct Post
        {
            public Transform part;
            public Vector3 position, scale;
            public Bounds bounds;
        }

        static RaycastHit[] hits = new RaycastHit[16];
        readonly List<Post> posts = new();
        RuntimeCutSurface[] descendantDecks=Array.Empty<RuntimeCutSurface>();
        readonly HashSet<GroundedPosts> descendantSupports=new();
        Transform deckFrame;
        PearlTide.Model.Buildings.PlatformOutline footprint;
        internal void SetFootprint(Transform deck,PearlTide.Model.Buildings.PlatformOutline shape)
        {
            deckFrame=deck; footprint=shape; dirty=true;
        }

        Vector3 Anchor(Post post)
        {
            if(!deckFrame || footprint==null)return post.position;
            var local=deckFrame.InverseTransformPoint(post.part.parent.TransformPoint(post.position));
            float u=Mathf.Clamp01(local.x+.5f),v=Mathf.Clamp01(local.z+.5f);
            Vector2 Edge(int side,float t)
            {
                int spans=footprint.sides[side].Count;
                if(spans==0)return footprint.At(side,0).point;
                float x=t*spans;
                int span=Mathf.Min((int)x,spans-1);
                return footprint.Evaluate(side,span,x-span);
            }
            var bottom=Vector2.Lerp(Edge(0,0),Edge(0,1),u);
            var top=Vector2.Lerp(Edge(2,1),Edge(2,0),u);
            var anchor=Vector2.Lerp(Edge(0,u),Edge(2,1-u),v)
                +Vector2.Lerp(Edge(3,1-v),Edge(1,v),u)-Vector2.Lerp(bottom,top,v);
            return post.part.parent.InverseTransformPoint(deckFrame.TransformPoint(new Vector3(anchor.x,local.y,anchor.y)));
        }
        bool fromFoot, dirty;
        Matrix4x4 lastPose;
        int poolRevision;


        internal void Configure(GroundSupportPattern model)
        {
            fromFoot = model.FromFoot;
            foreach (var mesh in model.GetComponentsInChildren<MeshFilter>())
            {
                var part = mesh.transform;
                if (mesh.sharedMesh && model.Matches(part))
                    posts.Add(new Post { part = part, position = part.localPosition,
                        scale = part.localScale, bounds = mesh.sharedMesh.bounds });
            }
            dirty = true;
        }

        internal void SetPlatformDecks(RuntimeCutSurface[] decks)
        {
            descendantDecks=decks;
            descendantSupports.Clear();
            foreach (var deck in decks)
                if (deck.GetComponentInParent<GroundedPosts>() is GroundedPosts owner) descendantSupports.Add(owner);
            dirty=true;
        }

        internal void Invalidate() => dirty = true;

        void LateUpdate()
        {
            var pose = transform.localToWorldMatrix;
            if (!dirty && lastPose == pose && (!deckFrame || poolRevision==CurvedPool.SupportRevision)) return;
            poolRevision=CurvedPool.SupportRevision;
            lastPose = pose;
            dirty = false;
            foreach (var post in posts)
            {
                var part = post.part;
                var anchor=Anchor(post);
                var rest = part.parent.localToWorldMatrix * Matrix4x4.TRS(anchor, part.localRotation, post.scale);
                var bounds=post.bounds;
                var top=rest.MultiplyPoint3x4(new Vector3(bounds.center.x,bounds.max.y,bounds.center.z));
                float topY=top.y;
                foreach(var deck in descendantDecks)
                    if(deck && deck.PlatformUnderside < topY && deck.OverlapsPost(rest,bounds))
                        topY=deck.PlatformUnderside;
                if(deckFrame)topY=CurvedPool.CapPost(deckFrame,rest,bounds,topY);
                float height=rest.MultiplyVector(Vector3.up*bounds.size.y).y;
                float dropFraction=height>.001f ? (top.y-topY)/height : 0;
                float ratio=Fit(rest,bounds,fromFoot,transform,top.y-topY,descendantSupports);
                part.localScale = new Vector3(post.scale.x, post.scale.y * ratio, post.scale.z);
                part.localPosition = anchor + part.localRotation * (Vector3.up * (post.scale.y * (post.bounds.max.y * (1f-ratio) - post.bounds.size.y*dropFraction)));
            }
        }

        internal static float Fit(Matrix4x4 rest, Bounds bounds, bool fromFoot, Transform exclude, float drop=0, HashSet<GroundedPosts> ignorePosts=null)
        {
            var top = rest.MultiplyPoint3x4(new Vector3(bounds.center.x, bounds.max.y, bounds.center.z));
            float height = rest.MultiplyVector(Vector3.up * bounds.size.y).y;
            if (height < .001f) return 1f;
            top.y-=drop;
            var origin = top + Vector3.up * (.025f - (fromFoot ? height : 0f));
            if (!TrySupport(Physics.defaultPhysicsScene, origin, exclude, null, out var support,ignorePosts)) return Mathf.Max(.001f,1f-drop/height);
            return Mathf.Max(fromFoot ? 1f : .001f, (top.y - support.y) / height);
        }

        internal static bool TrySupport(PhysicsScene scene, Vector3 origin, Transform exclude,
            Transform environment, out Vector3 support, HashSet<GroundedPosts> ignorePosts=null)
            => TrySupport(scene,new Ray(origin,Vector3.down),Mathf.Infinity,exclude,environment,out support,ignorePosts);

        internal static bool TrySupport(PhysicsScene scene, Ray ray, float reach, Transform exclude,
            Transform environment, out Vector3 support, HashSet<GroundedPosts> ignorePosts=null,
            float minUp = float.NegativeInfinity)
        {
            int count;
            while ((count = scene.Raycast(ray.origin, ray.direction, hits, reach,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == hits.Length)
                Array.Resize(ref hits, hits.Length * 2);
            support = default;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= nearest || hit.normal.y <= minUp || (exclude && hit.transform.IsChildOf(exclude)) ||
                    (environment && !hit.collider.transform.IsChildOf(environment)) ||
                    hit.collider is CharacterController || hit.collider.GetComponentInParent<WalkWater>() ||
                    hit.collider.GetComponentInParent<IIslandSeaSurface>() != null) continue;
                if(ignorePosts is { Count: >0 } && ignorePosts.Contains(hit.collider.GetComponentInParent<GroundedPosts>())) continue;
                nearest = hit.distance;
                support = hit.point;
            }
            return !float.IsPositiveInfinity(nearest);
        }
    }
}
