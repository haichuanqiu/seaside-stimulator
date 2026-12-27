using PearlTide.Model.Buildings;
using UnityEngine;
using System.Collections.Generic;

namespace PearlTide.Presentation
{
    public sealed class LinenWindowCurtains : WalkWindowOpening, IBuildingItemViewPart, IMovingParts
    {
        [SerializeField] MeshFilter panels;
        [SerializeField] Mesh openPanels, closedPanels;
        bool? defaultOpen;
        Mesh movingPanels, resizedOpen, resizedClosed;
        float clothScale=1f;
        Mesh Closed => resizedClosed ? resizedClosed : closedPanels;
        Mesh Opened => resizedOpen ? resizedOpen : openPanels;
        Vector3[] closedVertices, openVertices, vertices;
        Vector3[] closedNormals, openNormals, normals;
        Color32[] closedFoldLight, openFoldLight, foldLight;

        bool IMovingParts.MovesPart(Transform part) => !panels || part.IsChildOf(panels.transform);

        protected override Transform AimFrame => panels.transform;
        protected override Bounds OpeningBounds => closedPanels.bounds;
        protected override bool DefaultOpen => defaultOpen ?? true;
        internal override string Action => OpenNext ? GameText.Get("LinenWindowCurtains.Action") : GameText.Get("IslandBuildingEditor.Handbook.BindHandbook.5");

        public void ApplyItem(ItemNode item)
        {
            float width=Mathf.Abs(item.dimensions.x*item.transform.scale);
            bool resized=!Mathf.Approximately(clothScale,width);
            if(resized)
            {
                ReleaseMovingMesh();
                Release(resizedOpen);Release(resizedClosed);
                clothScale=width;
                resizedOpen=resizedClosed=null;
                if(!Mathf.Approximately(width,1f))
                {
                    resizedClosed=ResizeCloth(closedPanels,width);
                    resizedOpen=ResizeCloth(openPanels,width);
                }
            }
            if (!resized && defaultOpen == item.RequirePart<CurtainPart>().open) return;
            defaultOpen = item.RequirePart<CurtainPart>().open;
            ResetInteraction(InteractionReset.LayoutRestored);
        }

        protected override void ApplyTravel(float t)
        {
            if (t == 0f || t == 1f)
            {
                panels.sharedMesh = t == 1f ? Opened : Closed;
                if(panels.TryGetComponent<MeshCollider>(out var panelCollider))panelCollider.sharedMesh=panels.sharedMesh;
                ReleaseMovingMesh();
                return;
            }
            if (!movingPanels)
            {
                movingPanels = Instantiate(Closed);
                movingPanels.MarkDynamic();
                closedVertices = Closed.vertices;
                openVertices = Opened.vertices;
                vertices = new Vector3[closedVertices.Length];
                closedNormals = Closed.normals;
                openNormals = Opened.normals;
                normals = new Vector3[closedNormals.Length];
                closedFoldLight = Closed.colors32;
                openFoldLight = Opened.colors32;
                foldLight = new Color32[closedFoldLight.Length];
                var bounds = Closed.bounds;
                bounds.Encapsulate(Opened.bounds);
                movingPanels.bounds = bounds;
                panels.sharedMesh = movingPanels;
            }
            // The pleats and sliding rings have matching vertices in both authored poses.
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = Vector3.LerpUnclamped(closedVertices[i], openVertices[i], t);
                normals[i] = Vector3.LerpUnclamped(closedNormals[i], openNormals[i], t).normalized;
                foldLight[i] = Color32.LerpUnclamped(closedFoldLight[i], openFoldLight[i], t);
            }
            movingPanels.SetVertices(vertices);
            movingPanels.SetNormals(normals);
            movingPanels.SetColors(foldLight);
        }

        void ReleaseMovingMesh()
        {
            if (!movingPanels) return;
            if (Application.isPlaying) Destroy(movingPanels);
            else DestroyImmediate(movingPanels);
            movingPanels = null;
            closedVertices = openVertices = vertices = null;
            closedNormals = openNormals = normals = null;
            closedFoldLight = openFoldLight = foldLight = null;
        }

        // Each authored panel has two UV grids. Sample folds at their original spacing
        // while mapping the panel edges to the full open/closed span.
        static Mesh ResizeCloth(Mesh source,float width)
        {
            // The gathered panels already have a continuous waist and hem.
            // Scaling the parent stretches those together without moving the tie.
            if(source.subMeshCount==1)return Instantiate(source);
            var uv=source.uv;var pos=source.vertices;var norm=source.normals;var light=source.colors32;
            int rows=1;
            while(rows<uv.Length && uv[rows].x==0f && uv[rows].y>uv[rows-1].y)rows++;
            int intervals=Mathf.RoundToInt(1f/uv[rows].x);
            int skinSize=(intervals+1)*rows;
            int columns=Mathf.Clamp(Mathf.RoundToInt(intervals*width),2,1024);
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var colors=new List<Color32>();
            var coords=new List<Vector2>();var cloth=new List<int>();var rings=new List<int>();
            void Quad(int a,int b,int c,int d,bool reverse)
            {
                if(reverse){cloth.AddRange(new[]{a,c,b,a,d,c});}
                else cloth.AddRange(new[]{a,b,c,a,c,d});
            }
            for(int side=0;side<2;side++)
            {
                int first=vertices.Count;
                for(int skin=0;skin<2;skin++)
                {
                    int start=side*(pos.Length/2)+skin*skinSize;
                    for(int col=0;col<=columns;col++)
                    {
                        float t=col/(float)columns;
                        float station=Mathf.PingPong(t*width,1f)*intervals;
                        int left=Mathf.Min((int)station,intervals-1);
                        for(int row=0;row<rows;row++)
                        {
                            int a=start+left*rows+row,b=a+rows;
                            float f=station-left;
                            var v=Vector3.Lerp(pos[a],pos[b],f);
                            v.x=Mathf.Lerp(pos[start+row].x,pos[start+intervals*rows+row].x,t);
                            var normal=Vector3.Lerp(norm[a],norm[b],f).normalized;
                            if(Mathf.FloorToInt(t*width)%2!=0)normal.x=-normal.x;
                            vertices.Add(v);normals.Add(normal);colors.Add(Color32.Lerp(light[a],light[b],f));
                            coords.Add(new Vector2(t*width,uv[a].y));
                            if(col>0 && row>0)
                            {
                                int k=vertices.Count-1;
                                Quad(k-rows-1,k-rows,k,k-1,(skin==1) != (side==1));
                            }
                        }
                    }
                }
                int back=(columns+1)*rows;
                void Hem(int a,int b)=>Quad(first+a,first+b,first+back+b,first+back+a,side!=0);
                for(int col=0;col<columns;col++)
                {
                    Hem(col*rows,(col+1)*rows);
                    Hem((col+2)*rows-1,(col+1)*rows-1);
                }
                for(int row=0;row<rows-1;row++)
                {
                    Hem(row+1,row);Hem(columns*rows+row,columns*rows+row+1);
                }
            }
            var indices=new Dictionary<int,int>();
            foreach(int i in source.GetTriangles(1))
            {
                if(!indices.TryGetValue(i,out int k))
                {
                    indices.Add(i,k=vertices.Count);vertices.Add(pos[i]);normals.Add(norm[i]);
                    colors.Add(light[i]);coords.Add(uv[i]);
                }
                rings.Add(k);
            }
            var mesh=new Mesh{name=source.name+" (fitted)",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetColors(colors);mesh.SetUVs(0,coords);
            mesh.subMeshCount=2;mesh.SetTriangles(cloth,0);mesh.SetTriangles(rings,1);mesh.RecalculateBounds();
            return mesh;
        }

        static void Release(Mesh mesh)
        {
            if(!mesh)return;
            if(Application.isPlaying)Destroy(mesh);else DestroyImmediate(mesh);
        }

        void OnDestroy()
        {
            ReleaseMovingMesh();Release(resizedOpen);Release(resizedClosed);

        }
    }
}
