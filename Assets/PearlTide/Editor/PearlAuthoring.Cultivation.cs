using PearlTide.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Editor
{
    public static partial class PearlAuthoring
    {
        static void NurseryTray(PortView a,Transform parent)
        {
            var t=Cut(parent,"Propagation tray",0,0,1100,674,Shell,42,true);
            a.tray=t.gameObject;
            var shore=Cut(t,"Water",-337,0,427,674,C("BDE4DC"),42);
            Sketch(shore,2,0,114,292);
            Sketch(shore,10,-142,-5,96);
            Inky(shore,"珊瑚育种架",0,268,347,55,34,Lagoon,true);
            a.recipe=Inky(shore,"",-2,-93,390,62,26,Lagoon,true);
            a.instructions=Inky(shore,"",-2,-171,376,95,20,Lagoon);
            a.useCoral=Key(shore,"Decorate","去布置",0,-262,245,62,Leaf,Shell,23,1);
            a.backToBook=Key(t,"Back to field guide","回图鉴",444,277,145,55,Lagoon,Shell);
            var center=Box(t,"Tray",186,-4,608,610);
            Inky(center,"挑选两株亲本",0,277,554,46,25,Lagoon,true,TextAnchor.MiddleLeft);
            string[] names={"绯枝","碧冠","金阶","夜卷"};
            a.parents=new Button[4];
            for(int i=0;i<4;i++)
            {
                var b=a.parents[i]=Key(center,"Mother "+i,null,(i-1.5f)*145,187,130,108,C("F7E1B4"),Lagoon);
                ImageOf(b.transform,"Mother",0,12,76,76,Color.white,Coral(i));
                Inky(b.transform,names[i],0,-35,100,34,19,Lagoon,true);
            }
            Inky(center,"选空格育苗，点成熟的珊瑚收取",0,95,550,37,21,Lagoon,true,TextAnchor.MiddleLeft);
            a.plugs=new Button[8];a.cells=new Text[8];a.strains=new Image[8];
            for(int i=0;i<8;i++)
            {
                var b=a.plugs[i]=Key(center,"Nursery slot "+i,null,(i%4-1.5f)*145,19-(i/4)*101,129,89,C("C6E4D9"),Lagoon);
                a.strains[i]=ImageOf(b.transform,"Cutting",0,11,62,62,Color.white,Coral(4));
                a.cells[i]=Inky(b.transform,"",0,-26,116,31,17,Lagoon,true);
            }
            Inky(center,"已培育的品种",0,-165,550,41,22,Lagoon,true,TextAnchor.MiddleLeft);
            a.offspring=new Button[6];a.outputs=new Image[6];
            for(int i=0;i<6;i++)
            {
                var b=a.offspring[i]=Key(center,"Colony "+i,null,(i-2.5f)*96,-239,83,85,C("F1DBAA"),Lagoon);
                a.outputs[i]=ImageOf(b.transform,"Flower",0,0,70,72,Color.white,Coral(i+4));
            }
            a.tray.SetActive(false);
        }
    }
}
