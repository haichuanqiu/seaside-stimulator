using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace CoralBayNext.Editor
{
    // The imported meshes are shared between all reefs. No geometry is grown during play.
    [ScriptedImporter(5, "reefbank")]
    public sealed class ReefBankImporter : ScriptedImporter
    {
        [Serializable] private class Recipe { public int seed = 1451; public int variants = 12; }

        public override void OnImportAsset(AssetImportContext context)
        {
            var recipe = JsonUtility.FromJson<Recipe>(File.ReadAllText(context.assetPath));
            for (int i = 0; i < Mathf.Clamp(recipe.variants, 1, 32); i++)
            {
                for (int lod = 0; lod <= 1; lod++)
                {
                    var mesh = new Outcrop(recipe.seed + i * 173, lod == 1).Build(i);
                    mesh.name = $"Outcrop {i + 1:00} LOD{lod}";
                    context.AddObjectToAsset(mesh.name, mesh);
                    if (i == 0 && lod == 0) context.SetMainObject(mesh);
                }
            }
            for (int i = 0; i < 4; i++)
            {
                for (int lod = 0; lod <= 1; lod++)
                {
                    var mesh = new Outcrop(recipe.seed + 3907 + i * 173, lod == 1).BuildButtress();
                    mesh.name = $"Limestone spur {i + 1:00} LOD{lod}";
                    context.AddObjectToAsset(mesh.name, mesh);
                }
            }
            for (int i = 0; i < 10; i++)
            {
                var mesh = new Outcrop(recipe.seed + 8219 + i * 73, false).BuildSmallColony(i);
                mesh.name = $"Small colony {i + 1:00}";
                context.AddObjectToAsset(mesh.name, mesh);
            }
            for (int i = 0; i < 6; i++)
            {
                var stone = new Outcrop(recipe.seed + 11923 + i * 47, true).BuildLagoonStone(i);
                stone.name = $"Lagoon stone {i + 1:00}";
                context.AddObjectToAsset(stone.name, stone);
                var coral = new Outcrop(recipe.seed + 13109 + i * 61, true).BuildFringeCoral(i);
                coral.name = $"Fringe coral {i + 1:00}";
                context.AddObjectToAsset(coral.name, coral);
                if (i < 3)
                {
                    var weed = new Outcrop(recipe.seed + 15313 + i * 71, false).BuildSeaweed(i);
                    weed.name = $"Lagoon fronds {i + 1:00}";
                    context.AddObjectToAsset(weed.name, weed);
                }
            }
        }

        private sealed class Outcrop
        {
            const float Tau = 2 * Mathf.PI;
            readonly List<Vector3> vertices = new();
            readonly List<Color32> colors = new();
            readonly List<Vector2> surface = new();
            readonly List<int> triangles = new();
            readonly System.Random random;
            readonly bool distant;
            readonly float phase;

            static readonly Color[] PlateTints = {
                new(.85f,.27f,.059f), new(.90f,.29f,.21f), new(.68f,.49f,.10f), new(.47f,.17f,.39f)
            };
            static readonly Color[] BranchTints = {
                new(.94f,.49f,.14f), new(.56f,.26f,.68f), new(.73f,.65f,.24f), new(.92f,.34f,.37f)
            };

            public Outcrop(int seed, bool distant)
            {
                random = new System.Random(seed);
                this.distant = distant;
                phase = Range(0, Tau);
            }
            float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            static Vector3 Radial(float a) => new(Mathf.Cos(a), 0, Mathf.Sin(a));
            int Vertex(Vector3 p, Color tint, float sway, float kind, float band)
            {
                int index = vertices.Count;
                vertices.Add(p);
                tint.a = sway;
                colors.Add(tint);
                surface.Add(new Vector2(kind, band));
                return index;
            }
            void Join(int bottom, int top, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    int j = (i + 1) % count;
                    triangles.Add(bottom+i); triangles.Add(top+i); triangles.Add(bottom+j);
                    triangles.Add(bottom+j); triangles.Add(top+i); triangles.Add(top+j);
                }
            }
            void Cap(int ring, int count, int center)
            {
                for (int i = 0; i < count; i++)
                {
                    triangles.Add(ring+i); triangles.Add(center); triangles.Add(ring+(i+1)%count);
                }
            }

            // Ring profiles give limestone a broken shelf and living boulders a rounded crown.
            void Boulder(Vector3 origin, Vector3 size, bool living, Color tint)
            {
                int sides = distant ? 9 : 18;
                float seed = Range(0,Tau);
                float[] heights = { -.77f, .06f, .49f, .77f, .95f };
                float[] widths = living ? new[]{.83f,1f,.94f,.75f,.40f} : new[]{.91f,1f,1.08f,.83f,.47f};
                int last = 0;
                for (int k = 0; k < heights.Length; k++)
                {
                    int ring = vertices.Count;
                    for (int j = 0; j < sides; j++)
                    {
                        float a = Tau*j/sides, r = widths[k]*(1 + .13f*Mathf.Sin(3*a+seed) + .074f*Mathf.Cos(5*a-seed+k*.24f));
                        float y = heights[k] + (.055f*Mathf.Sin(3*a-seed+k*.4f)+.04f*Mathf.Sin(7*a+seed));
                        var p = origin + Vector3.Scale(Radial(a)*r + Vector3.up*y, size);
                        float light = .66f + .33f*k/4f + .065f*Mathf.Sin(2*a+seed);
                        Vertex(p, tint*light, 0, living ? 2 : 0, y);
                    }
                    if (k > 0) Join(last, ring, sides);
                    last = ring;
                }
                Cap(last, sides, Vertex(origin + Vector3.up*size.y, tint, 0, living ? 2 : 0, 1));
            }

            // Attached, eccentric whorls with a dark underside and a narrow growing margin.
            void Plate(Vector3 origin, float radius, float heading, Color tint)
            {
                float seed = Range(0,Tau), lean=Range(-.12f,.19f), ruffle=Range(.08f,.21f);
                int sides = distant ? 11 : 36;
                float[] radii = {.12f,.66f,.96f,1f,.94f,.70f,.40f,.09f};
                float[] heights = {-.23f,-.14f,-.058f,.005f,.025f,-.008f,-.075f,-.105f};
                int last=0;
                for(int k=0;k<radii.Length;k++)
                {
                    if(distant && (k==1 || k==4 || k==5)) continue;
                    int ring=vertices.Count;
                    for(int j=0;j<sides;j++)
                    {
                        float a=Tau*j/sides, u=radii[k];
                        float edge=1+.15f*Mathf.Sin(3*a+seed)+.10f*Mathf.Cos(5*a-seed)+.045f*Mathf.Sin(9*a+seed);
                        var offset = Radial(a+heading)*(u*edge);
                        offset += Radial(heading)*(.23f*u*Mathf.Cos(a));
                        offset.y = heights[k]+u*(lean*Mathf.Cos(a)+u*ruffle*(Mathf.Sin(3*a+seed)+.38f*Mathf.Cos(5*a-seed))) + u*u*.07f*Mathf.Cos(2*a+seed);
                        Color c=k<3?tint*.40f:k==3?Color.Lerp(tint,new Color(.97f,.83f,.64f),.43f):Color.Lerp(tint*.73f,tint,u);
                        Vertex(origin+radius*offset,c,0,1,u);
                    }
                    if(k>0)Join(last,ring,sides);
                    last=ring;
                }
                Cap(last,sides,Vertex(origin-Vector3.up*.105f*radius,tint*.83f,0,1,0));
            }

            void Limb(Vector3 a, Vector3 b, float r0, float r1, Color color, float growth, bool soft, bool tip)
            {
                var axis=(b-a).normalized;
                var tangent=Vector3.Cross(axis,Mathf.Abs(axis.y)>.95f?Vector3.right:Vector3.up).normalized;
                var side=Vector3.Cross(tangent,axis);
                int n=distant?4:6, start=vertices.Count;
                float endGrowth=Mathf.Min(1,growth+.30f);
                for(int k=0;k<2;k++)
                {
                    for(int j=0;j<n;j++)
                    {
                        float angle=Tau*j/n;
                        var offset=tangent*Mathf.Cos(angle)+side*Mathf.Sin(angle);
                        float weight=k==0?growth:endGrowth;
                        var tint=Color.Lerp(color*.77f,color,weight);
                        if(tip && k==1)tint=Color.Lerp(tint,new Color(1,.84f,.69f),.51f);
                        Vertex((k==0?a:b)+(k==0?r0:r1)*offset,tint,soft?weight:0,3,weight);
                    }
                }
                Join(start,start+n,n);
                if(tip)Cap(start+n,n,Vertex(b+axis*r1*.68f,Color.Lerp(color,Color.white,.48f),soft?endGrowth:0,3,1));
            }
            void Bush(Vector3 origin, float size, float angle, Color color, bool fan)
            {
                int stems=fan?7:9;
                var across=Radial(angle);
                for(int j=0;j<stems;j++)
                {
                    float t=j/(float)(stems-1)*2-1;
                    var spread=fan?across*t:Radial(j*2.39996f+angle)*Mathf.Sqrt((j+.5f)/stems)*1.34f;
                    var root=origin+spread*size*.13f;
                    var fork=root+size*(spread*.30f+Vector3.up*Range(.30f,.52f));
                    bool visible = !distant || j%2==0;
                    if(visible) Limb(root,fork,size*.067f,size*.052f,color,0,fan,false);
                    for(int arm=-1;arm<=1;arm+=2)
                    {
                        var delta=fan?across*arm:Radial(angle+j*2.4f+arm*1.13f);
                        var elbow=fork+size*(delta*.19f+spread*.22f+Vector3.up*Range(.18f,.37f));
                        if(visible) Limb(fork,elbow,size*.055f,size*.038f,color,.28f,fan,false);
                        for(int tip=-1;tip<=1;tip+=2)
                        {
                            var dir=fan?across*tip:Radial(angle+j+tip*1.36f);
                            var end=elbow+size*(dir*.12f+spread*.09f+Vector3.up*Range(.10f,.25f));
                            if(visible && (!distant || tip==arm))
                                Limb(elbow,end,size*.040f,size*.021f,color,.65f,fan,true);
                            if(!distant && !fan)
                            {
                                var bud=Vector3.Lerp(elbow,end,.50f);
                                Limb(bud,bud+size*(dir*.059f+Vector3.up*.082f),size*.023f,size*.014f,color,.75f,false,true);
                            }
                        }
                    }
                }
            }
            public Mesh Build(int variant)
            {
                float height=Range(.82f,1.30f), width=Range(.88f,1.16f);
                var rock=Color.Lerp(new Color(.39f,.34f,.29f),new Color(.52f,.47f,.39f),Range(0,1));
                Boulder(Vector3.zero,new Vector3(width,height,.88f),false,rock);
                // Low rock shoulders and rubble bury the tall centre in the sand.
                for(int j=0;j<9;j++)
                {
                    float a=phase+j*2.4f, r=j<4?Range(.63f,.93f):Range(.99f,1.48f);
                    float s=j<4?Range(.44f,.80f):Range(.14f,.38f);
                    Boulder(Radial(a)*r,new Vector3(s,s*Range(.52f,.86f),s*Range(.70f,1.11f)),false,rock*Range(.80f,1.08f));
                }
                var plate=PlateTints[variant%PlateTints.Length];
                var branch=BranchTints[(variant/2+1)%BranchTints.Length];
                int form=variant%5;
                // Adjacent heads can be a terraced wall, a thicket, a boulder field,
                // exposed spur or broad table. Their outlines differ even at swimming distance.
                int shelves = new[]{18,4,4,3,8}[form];
                for(int j=0;j<shelves;j++)
                {
                    float tier=j%3, a=phase+(j/3)*2.35f+tier*.62f+Range(-.23f,.23f);
                    var anchor=Radial(a)*width*(1.03f-tier*.16f)+Vector3.up*height*(.31f+tier*.27f);
                    Plate(anchor,Range(.43f,.84f)*(1.14f-tier*.09f),a,Color.Lerp(plate,rock,Range(0,.26f))*Range(.92f,1.08f));
                }
                int crowns=new[]{1,7,2,2,1}[form];
                for(int j=0;j<crowns;j++)
                {
                    float a=phase+j*2.4f;
                    var anchor=Radial(a)*Range(.29f,.68f)+Vector3.up*height*Range(.74f,.85f);
                    float span=form==1?Range(.62f,.94f):Range(.32f,.61f);
                    Bush(anchor,span,a,branch,(form==2 || form==3) && j%2==0);
                }
                if(form==4)
                {
                    float a=phase+.4f;
                    var table=Vector3.up*(height+.12f)+Radial(a)*.13f;
                    Limb(table-Vector3.up*.40f,table,.19f,.26f,plate,0,false,false);
                    Plate(table,1.30f,a,plate);
                    // Small upright corallites turn the wide plate into a granular tabletop.
                    for(int j=0;j<88;j++)
                    {
                        float radius=1.01f*Mathf.Sqrt((j+.5f)/88), theta=j*2.39996f+a;
                        var p=table+Radial(theta)*radius-Vector3.up*.13f;
                        var top=p+Vector3.up*Range(.18f,.38f);
                        if(!distant || j%4==0)Limb(p,top,.049f,.032f,plate,.76f,false,true);
                    }
                }
                for(int j=0;j<(form==2?8:3);j++)
                {
                    float a=phase+j*2.4f+.95f, s=form==2?Range(.40f,.75f):Range(.24f,.46f);
                    bool summit=form==2 && j<3;
                    Boulder(Radial(a)*(summit?.36f:Range(.65f,.99f))+Vector3.up*height*(summit?.85f:Range(.40f,.61f)),
                        new Vector3(s,s*Range(.64f,.99f),s*.91f),true,Color.Lerp(new Color(.61f,.56f,.29f),plate,Range(.1f,.5f)));
                }
                return FinishMesh();
            }

            public Mesh BuildButtress()
            {
                // Overlapping limestone beds form shelves for colonies at several elevations.
                Color stone = Color.Lerp(new Color(.42f,.37f,.31f), new Color(.54f,.46f,.38f), Range(0,1));
                Boulder(Vector3.zero, new Vector3(1.16f,.42f,.97f), false, stone);
                Vector3 shoulder = Radial(phase) * .23f;
                Boulder(shoulder + Vector3.up*.14f, new Vector3(.81f,.64f,.79f), false, stone*.96f);
                Boulder(shoulder + Vector3.up*.45f + Radial(phase+.8f)*.13f,
                    new Vector3(.61f,.58f,.53f), false, stone);
                for (int j = 0; j < 5; j++)
                {
                    float angle = phase + j*2.4f;
                    float width = Range(.36f,.64f);
                    Boulder(Radial(angle)*Range(.55f,.94f), new Vector3(width,Range(.22f,.55f),width*.88f), false, stone*Range(.84f,1.03f));
                }
                return FinishMesh();
            }

            public Mesh BuildLagoonStone(int variant)
            {
                Color limestone = Color.Lerp(new Color(.44f,.42f,.36f), new Color(.34f,.38f,.35f), variant / 5f);
                float length = Range(.5f,.84f);
                float width = length * Range(.54f,.94f);
                float height = length * (variant % 2 == 0 ? .34f : .75f);
                Boulder(Vector3.zero, new Vector3(length,height,width), false, limestone);
                if (variant % 3 == 1)
                    Boulder(Radial(phase)*width*.72f, new Vector3(width*.65f,height*.69f,width*.6f), false, limestone*.86f);
                return FinishMesh();
            }

            public Mesh BuildFringeCoral(int variant)
            {
                var stone = new Color(.41f,.38f,.32f);
                var crown = PlateTints[variant % PlateTints.Length];
                Boulder(Vector3.zero, new Vector3(.44f,.19f,.32f), false, stone);
                if (variant % 3 == 0)
                {
                    Bush(Vector3.up*.12f, Range(.50f,.79f), phase, BranchTints[variant % BranchTints.Length], false);
                }
                else if (variant % 3 == 1)
                {
                    for (int i = 0; i < 4; i++)
                        Plate(Vector3.up*(.08f+i*.085f)+Radial(phase+i*2.4f)*.15f, .42f-i*.047f, phase+i, crown);
                }
                else
                {
                    for (int i = 0; i < 5; i++)
                        Boulder(Radial(phase+i*2.4f)*Range(.10f,.25f)+Vector3.up*.09f,
                            new Vector3(.24f,Range(.14f,.43f),.20f), true, Color.Lerp(crown,stone,Range(0,.34f)));
                }
                return FinishMesh();
            }

            public Mesh BuildSeaweed(int variant)
            {
                var olive = new Color(.087f,.25f,.045f);
                var lime = new Color(.38f,.55f,.076f);
                for (int stem = 0; stem < 3 + variant; stem++)
                {
                    float heading = phase + stem * 2.40f;
                    Vector3 lean = Radial(heading);
                    float height = Range(1.25f,2.7f);
                    Vector3 Stipe(float t) => lean * (.12f + .47f*t*t)
                        + Vector3.up * (height*t) + Radial(heading+1.5f) * (.12f*t*Mathf.Sin(t*5+heading));
                    int levels = 7 + variant;
                    for (int j=0; j<levels; j++)
                    {
                        float t = j/(float)levels;
                        Vector3 basePoint = Stipe(t);
                        Limb(basePoint,Stipe((j+1f)/levels),.025f-.014f*t,.023f-.014f*t,olive,t,true,false);
                        var along = Radial(heading + j*2.78f);
                        var across = Vector3.Cross(Vector3.up,along);
                        float length = Range(.33f,.58f)*(1-.5f*t);
                        int first = vertices.Count;
                        for (int k=0;k<=5;k++)
                        {
                            float u=k/5f;
                            float width=length*(.02f+.29f*Mathf.Sin(Mathf.PI*u));
                            var spine=basePoint+length*(along*(u*.82f)+Vector3.up*(u*u*.94f+.12f*Mathf.Sin(u*Mathf.PI)));
                            var tint=Color.Lerp(olive,lime,.17f+.62f*u+.18f*t);
                            Vertex(spine-across*width,tint*.79f,t,4,u);
                            Vertex(spine+Vector3.up*width*.30f,tint,t,4,u);
                            Vertex(spine+across*width,tint*.88f,t,4,u);
                            if(k==0)continue;
                            for(int strip=0;strip<2;strip++)
                            {
                                int a=first+(k-1)*3+strip;
                                triangles.AddRange(new[]{a,a+1,a+3,a+1,a+4,a+3});
                            }
                        }
                    }
                }
                return FinishMesh();
            }

            public Mesh BuildSmallColony(int variant)
            {
                Color branch = BranchTints[variant % BranchTints.Length];
                Color plate = PlateTints[variant % PlateTints.Length];
                switch (variant % 5)
                {
                    case 0: // A single young staghorn with a few short lateral shoots.
                        var fork = Vector3.up * .17f;
                        Limb(Vector3.zero, fork, .034f, .025f, branch, 0, false, false);
                        for (int i = 0; i < 4; i++)
                        {
                            Vector3 axis = Radial(phase + i*2.4f);
                            Vector3 end = fork + axis*Range(.07f,.16f) + Vector3.up*Range(.10f,.20f);
                            Limb(fork, end, .025f, .012f, branch, .4f, false, true);
                            Limb(Vector3.Lerp(fork,end,.5f), end + Vector3.up*.052f - axis*.057f,
                                .017f, .009f, branch, .68f, false, true);
                        }
                        break;
                    case 1:
                        Plate(Vector3.up*.045f, Range(.13f,.24f), phase, plate);
                        break;
                    case 2:
                        Boulder(Vector3.zero, new Vector3(.18f,.12f,.15f), true, plate);
                        break;
                    case 3:
                        Bush(Vector3.zero, Range(.26f,.36f), phase, branch, true);
                        break;
                    default: // Short finger coral with a common encrusting foot.
                        Boulder(Vector3.zero, new Vector3(.11f,.035f,.105f), true, branch);
                        for (int i = 0; i < 6; i++)
                        {
                            Vector3 offset = Radial(i*2.4f+phase)*Range(.012f,.085f);
                            Limb(offset, offset*1.45f+Vector3.up*Range(.085f,.22f), .028f,.019f,branch,.4f,false,true);
                        }
                        break;
                }
                return FinishMesh();
            }

            Mesh FinishMesh()
            {
                var mesh=new Mesh();
                mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0,surface); mesh.SetTriangles(triangles,0);
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                var bounds=mesh.bounds; bounds.Expand(.18f); mesh.bounds=bounds;
                return mesh;
            }
        }
    }
}
