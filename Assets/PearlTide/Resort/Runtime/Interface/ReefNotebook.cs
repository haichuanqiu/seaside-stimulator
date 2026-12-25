using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace PearlResort
{
    internal sealed class ReefNotebook
    {
        sealed class Recipe
        {
            public int[] inputs;
            public int key;
            public Form[] outcomes;
        }

        readonly VisualElement root,grid;
        readonly DeskWords w;
        readonly IslandPlay.ReefWords reef;
        readonly Sprite[] icons;
        readonly ReefGarden garden;
        readonly List<Recipe> mixes=new(),pairs=new(),visible=new();
        readonly Button[] filters=new Button[7];
        int page,filter=-1,columns=2,rows=5;
        bool giant;
        int PageSize=>columns*rows;

        public ReefNotebook(VisualElement root,DeskWords text,IslandPlay.ReefWords names,Sprite[] sprites,ReefGarden model)
        {
            this.root=root;grid=root.Q("recipeGrid");w=text;reef=names;icons=sprites;garden=model;
            for(int a=0;a<6;a++)
            for(int b=a;b<6;b++)
            for(int c=b;c<6;c++)
            for(int d=c;d<6;d++)
            {
                var stock=new List<int>{4*a,4*b,4*c,4*d};
                var special=ReefGarden.Recipe(stock,0);
                mixes.Add(new Recipe{inputs=new[]{a,b,c,d},key=ReefGarden.RecipeId(stock),
                    outcomes=special==Form.Mixed?new[]{Form.Mixed}:new[]{Form.Mixed,special}});
            }
            for(int a=0;a<10;a++)
            for(int b=a;b<10;b++)
                if(ReefGarden.Pair((Form)a,(Form)b,out var result)>0)
                    pairs.Add(new Recipe{inputs=new[]{a,b},key=ReefGarden.PairId((Form)a,(Form)b),outcomes=new[]{result}});
            for(int i=0;i<filters.Length;i++)
            {
                int id=i-1;
                var button=filters[i]=root.Q<Button>("filter"+i);
                button.text=i==0?w.filter:reef.species[id];
                button.clicked+=()=>{filter=id;Open(false);};
            }
            root.Q<Button>("backPage").clicked+=()=>{if(page>0){page--;Render();}};
            root.Q<Button>("morePage").clicked+=()=>{if((page+1)*PageSize<visible.Count){page++;Render();}};
            grid.RegisterCallback<GeometryChangedEvent>(Resize);
        }

        void Resize(GeometryChangedEvent e)
        {
            if(e.newRect.height<1||e.newRect.width<1||visible.Count==0)return;
            int across=e.newRect.width>=890?2:1;
            int down=Mathf.Clamp(Mathf.FloorToInt(e.newRect.height/86),1,12);
            if(across==columns&&down==rows)return;
            int first=page*PageSize;
            columns=across;rows=down;page=first/PageSize;
            Render();
        }

        public void Open(bool usePairs)
        {
            giant=usePairs;page=0;visible.Clear();
            root.Q("speciesFilters").style.display=giant?DisplayStyle.None:DisplayStyle.Flex;
            for(int i=0;i<filters.Length;i++)filters[i].EnableInClassList("active",filter==i-1);
            int found=0,total=0;
            foreach(var recipe in giant?pairs:mixes)
            {
                if(!giant&&filter>=0&&System.Array.IndexOf(recipe.inputs,filter)<0)continue;
                visible.Add(recipe);
                foreach(var result in recipe.outcomes)
                {
                    total++;
                    if(garden.Known(recipe.key,result))found++;
                }
            }
            if(!giant&&filter>=0)
                visible.Sort((a,b)=>{
                    int order=Count(b.inputs,filter).CompareTo(Count(a.inputs,filter));
                    for(int i=0;i<4&&order==0;i++)order=a.inputs[i].CompareTo(b.inputs[i]);
                    return order;
                });
            root.Q<Label>("researchTotal").text=string.Format(w.total,found,total);
            Render();
        }

        void Icon(VisualElement line,int index,string name,bool known)
        {
            var cell=new Label(known?"":"?"){tooltip=known?name:w.locked};
            cell.AddToClassList(known?"ingredient":"unknown");
            if(known)cell.style.backgroundImage=new StyleBackground(icons[index]);
            line.Add(cell);
        }

        static int Count(int[] values,int species)
        {
            int count=0;
            foreach(int value in values)if(value==species)count++;
            return count;
        }

        void Ingredients(VisualElement input,int[] values)
        {
            input.AddToClassList("fourSlots");
            // The four sockets correspond to the four plants, even for repeated species.
            void Add(int species)
            {
                var socket=new VisualElement{tooltip=reef.species[species]};
                socket.AddToClassList("coralSocket");
                socket.EnableInClassList("matching",species==filter);
                int dye=species switch{4=>2,5=>3,_=>species%4};
                Icon(socket,24+species*4+dye,reef.species[species],true);
                input.Add(socket);
            }
            foreach(int n in values)if(n==filter)Add(n);
            foreach(int n in values)if(n!=filter)Add(n);
        }

        void Render()
        {
            grid.Clear();
            root.Q("notebook").EnableInClassList("single",columns==1);
            for(int i=page*PageSize;i<Mathf.Min(visible.Count,(page+1)*PageSize);i++)
            {
                var recipe=visible[i];
                var line=new VisualElement();
                line.AddToClassList("recipeLine");
                line.style.height=Length.Percent(99.9f/rows);
                var input=new VisualElement();input.AddToClassList("recipeInputs");
                if(giant)
                {
                    foreach(int n in recipe.inputs)
                        Icon(input,48+n,reef.forms[n],garden.discoveries!=null&&garden.discoveries.Exists(k=>(k&15)==n));
                }
                else Ingredients(input,recipe.inputs);
                line.Add(input);
                var arrow=new Label("→");arrow.AddToClassList("recipeArrow");line.Add(arrow);
                var output=new VisualElement();output.AddToClassList("recipeOutput");
                foreach(var result in recipe.outcomes)
                    Icon(output,48+(int)result,reef.forms[(int)result],garden.Known(recipe.key,result));
                line.Add(output);
                grid.Add(line);
            }
            int pages=(visible.Count+PageSize-1)/PageSize;
            root.Q<Label>("pageIndex").text=$"{page+1}   /   {pages}";
            root.Q("backPage").SetEnabled(page>0);
            root.Q("morePage").SetEnabled(page+1<pages);
            root.Q("pager").style.visibility=pages>1?Visibility.Visible:Visibility.Hidden;
        }
    }
}
