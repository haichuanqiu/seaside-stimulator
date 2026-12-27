using System;
using System.Collections.Generic;
using System.IO;
using PearlTide.Presentation;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlTide.Editor
{
    [ScriptedImporter(5, "reeffishpt")]
    public sealed class ReefFishImporter : ScriptedImporter
    {
        [Serializable] public class Habitat
        {
            public string name;
            public Vector3 center;
            public float yaw, radius, verticalRange, length;
            public int seed, count, species;
            public ReefFishParticles.Swim swim;
        }
        [Serializable] public class Layout { public Habitat[] habitats; }

        static readonly Color32[] Primary = {
            new(147,210,224,255), new(40,177,250,255), new(252,174,52,255),
            new(187,104,227,255), new(50,216,175,255), new(248,115,109,255)
        };
        static readonly Color32[] Accent = {
            new(221,240,244,255), new(61,111,228,255), new(249,224,96,255),
            new(233,145,212,255), new(143,231,119,255), new(255,176,102,255)
        };

        public override void OnImportAsset(AssetImportContext context)
        {
            // A fresh platform import can run before the shader name registry is populated.
            const string path = "Assets/PearlTide/Shaders/ReefFishParticle.shader";
            context.DependsOnArtifact(path);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            if (!shader) throw new InvalidOperationException("Missing reef fish shader: " + path);
            var material = new Material(shader) {name="Background fish scales"};
            context.AddObjectToAsset("scales",material);
            var shapes = new Mesh[Primary.Length][];
            for (int species = 0; species < shapes.Length; species++)
            {
                var mesh = FishShape(species);
                mesh.name = $"Fish {species+1} tail 1";
                shapes[species] = new[] { mesh };
                context.AddObjectToAsset(mesh.name,mesh);
            }
            var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(context.assetPath));
            var root = new GameObject("Background reef fish");
            root.SetActive(false);
            int reefLayer = LayerMask.NameToLayer("UnderwaterReefFish");
            foreach (var h in layout.habitats)
            {
                var go = new GameObject(h.name) { layer = reefLayer };
                go.transform.SetParent(root.transform,false);
                go.transform.SetLocalPositionAndRotation(h.center, Quaternion.Euler(0,h.yaw,0));
                var system = go.AddComponent<ParticleSystem>();
                system.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = system.main;
                main.playOnAwake = false;
                main.maxParticles = h.count;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startRotation3D = true;
                var emission = system.emission; emission.enabled = false;
                var shape = system.shape; shape.enabled = false;
                var display = go.GetComponent<ParticleSystemRenderer>();
                display.renderMode = ParticleSystemRenderMode.Mesh;
                display.alignment = ParticleSystemRenderSpace.Local;
                display.SetMeshes(shapes[h.species]);
                display.sharedMaterial = material;
                display.enableGPUInstancing = false;
                display.shadowCastingMode = ShadowCastingMode.Off;
                display.SetActiveVertexStreams(new List<ParticleSystemVertexStream> {
                    ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal,
                    ParticleSystemVertexStream.Tangent, ParticleSystemVertexStream.Color,
                    ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.SizeX
                });
                var fish = go.AddComponent<ReefFishParticles>();
                fish.swim=h.swim; fish.seed=h.seed; fish.count=h.count; fish.radius=h.radius;
                fish.verticalRange=h.verticalRange; fish.length=h.length;
                fish.primary=Primary[h.species]; fish.accent=Accent[h.species];
            }
            root.SetActive(true);
            context.AddObjectToAsset("root",root);
            context.SetMainObject(root);
        }

        // +Z is the nose. The longitudinal rings stay fixed at the head and bend at the tail.
        static Mesh FishShape(int species)
        {
            float[] heights = {.11f,.19f,.22f,.16f,.12f,.17f};
            float height = heights[species], width = .07f+height*.24f;
            float[] stations = {-.32f,-.22f,-.02f,.18f,.31f,.40f,.45f};
            float[] profile = {.13f,.56f,.97f,1,.79f,.45f,.07f};
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var weights = new List<Vector2>();
            var tangents = new List<Vector4>();
            var faces = new List<int>();
            int Vertex(Vector3 p,Vector2 tex)
            {
                float bend=Mathf.Clamp01((.10f-p.z)/.65f);
                weights.Add(new Vector2(.16f*bend*bend,0));
                tangents.Add(new Vector4(1,0,0,1));
                vertices.Add(p); uv.Add(tex); return vertices.Count-1;
            }
            const int sides=8;
            for (int ring=0;ring<stations.Length;ring++)
            {
                for (int j=0;j<sides;j++)
                {
                    float angle=j*2*Mathf.PI/sides, y=Mathf.Sin(angle);
                    Vertex(new Vector3(Mathf.Cos(angle)*width*profile[ring],y*height*profile[ring],stations[ring]),
                        new Vector2(stations[ring]+.5f,.50f+y*profile[ring]*.48f));
                    if(ring==0)continue;
                    int a=(ring-1)*sides+j, b=(ring-1)*sides+(j+1)%sides;
                    faces.AddRange(new[]{a,b,a+sides,b,b+sides,a+sides});
                }
            }
            for(int j=1;j<sides-1;j++)
            {
                int nose=(stations.Length-1)*sides;
                faces.AddRange(new[]{nose,nose+j,nose+j+1,0,j+1,j});
            }
            void Fin(Vector3 a,Vector3 b,Vector3 c)
            {
                int i=Vertex(a,new Vector2(0,-1));
                Vertex(b,new Vector2(0,-1));Vertex(c,new Vector2(0,-1));
                faces.AddRange(new[]{i,i+1,i+2});
            }
            float fork=species==0||species==4?.19f:.14f;
            var joint=new Vector3(0,0,-.27f);var notch=new Vector3(0,0,-.46f);
            Fin(joint,new Vector3(0,fork,-.55f),notch);
            Fin(joint,notch,new Vector3(0,-fork,-.55f));
            Fin(new Vector3(0,height*.86f,-.13f),new Vector3(0,height*1.44f,-.08f),new Vector3(0,height*.92f,.15f));
            foreach(int sign in new[]{-1,1})
                Fin(new Vector3(sign*width,-.02f,.15f),new Vector3(sign*width*1.8f,-.08f,-.08f),new Vector3(sign*width,-.055f,.035f));
            var mesh=new Mesh();
            mesh.SetVertices(vertices); mesh.SetUVs(0,uv); mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();mesh.SetTangents(tangents);mesh.SetUVs(1,weights);mesh.RecalculateBounds();
            return mesh;
        }
    }
}
