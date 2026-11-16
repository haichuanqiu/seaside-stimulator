using System;
using CoralBayNext.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace CoralBayNext.Editor
{
    // Creates an independently authored prefab; no other special item's UI is copied.
    public static class YachtUISetup
    {
        const string Path="Assets/CoralBayNext/Prefabs/UI/yachtEditorUI.prefab";
        static readonly Color Background=new Color(.015f,.25f,.29f,.97f),Field=new Color(.015f,.16f,.19f,1),ButtonColor=new Color(.1f,.42f,.42f,1),White=new Color(.94f,.98f,.97f,1);
        static Font font;

        [MenuItem("Tools/Coral Bay Next/Rebuild Yacht Editor UI")]
        public static void Rebuild()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出运行模式。");
            var definition=AssetDatabase.LoadAssetAtPath<YachtDefinition>("Assets/CoralBayNext/Data/Yacht.asset");
            if(!definition)throw new InvalidOperationException("找不到帆船定义。");
            var ui=Create(Path);definition.editorUIPrefab=ui;EditorUtility.SetDirty(definition);AssetDatabase.SaveAssets();
        }
        public static YachtEditorUI Create(string path)
        {
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var root=new GameObject("Yacht Editor UI",typeof(RectTransform));
            try
            {
                var full=(RectTransform)root.transform;full.anchorMin=Vector2.zero;full.anchorMax=Vector2.one;full.offsetMin=full.offsetMax=Vector2.zero;
                var ui=root.AddComponent<YachtEditorUI>();
                var properties=Panel("Yacht properties",full,1160,145,400,470);
                var common=properties.gameObject.AddComponent<BuildingPropertiesUI>();ui.properties=common;
                common.selection=Label(properties,"选中：帆船码头",16,14,360,34,19);
                common.selectionIcon=Image("Icon",properties,360,16,20,20,Color.white);common.selectionIcon.enabled=false;
                Label(properties,"名称",16,55,70,26,16);common.nameField=Input(properties,"Name",90,55,294,32,"帆船码头");
                Label(properties,"位置 X / Y / Z",16,96,365,25,16);
                common.x=Input(properties,"Position X",16,124,112,34,"0");common.y=Input(properties,"Position Y",144,124,112,34,"0");common.z=Input(properties,"Position Z",272,124,112,34,"0");
                Label(properties,"旋转 Y",16,168,175,24,16);Label(properties,"统一缩放",206,168,175,24,16);
                common.yaw=Input(properties,"Rotation",16,194,175,34,"0");common.scale=Input(properties,"Scale",206,194,178,34,"1");
                common.apply=Button(properties,"Apply transform","应用变换",16,244,170,38);common.duplicate=Button(properties,"Duplicate","复制",198,244,87,38);common.delete=Button(properties,"Delete","删除",297,244,87,38);
                ui.editPath=Button(properties,"Enter route editor","进入航线编辑",16,315,368,44);
                var pathPanel=Panel("Route editor",full,1160,145,400,470);ui.pathPanel=pathPanel.gameObject;
                Label(pathPanel,"帆船航线",16,15,260,34,21);ui.close=Button(pathPanel,"Close route editor","完成",296,14,88,36);
                Label(pathPanel,"码头是起点，船会沿航线航行并返回。",16,57,368,27,14);
                ui.previous=Button(pathPanel,"Previous waypoint","‹",16,98,54,38);ui.pointLabel=Label(pathPanel,"码头起点",78,98,244,38,17);ui.pointLabel.alignment=TextAnchor.MiddleCenter;ui.next=Button(pathPanel,"Next waypoint","›",330,98,54,38);
                Label(pathPanel,"相对码头 X / Z（米）",16,150,368,26,16);
                ui.x=Input(pathPanel,"Waypoint X",16,179,175,36,"0");ui.z=Input(pathPanel,"Waypoint Z",208,179,176,36,"0");
                Label(pathPanel,"航速（米 / 秒）",16,226,368,26,16);ui.speed=Input(pathPanel,"Sailing speed",16,255,368,36,"3");
                ui.apply=Button(pathPanel,"Apply waypoint","应用航点与航速",16,308,368,40);
                ui.insert=Button(pathPanel,"Add waypoint","添加航点",16,360,176,40);ui.remove=Button(pathPanel,"Remove waypoint","删除航点",208,360,176,40);
                Label(pathPanel,"可直接在场景中拖动航点。",16,419,368,27,14);pathPanel.gameObject.SetActive(false);
                Navigate(new Selectable[]{common.nameField,common.x,common.y,common.z,common.yaw,common.scale,common.apply,common.duplicate,common.delete,ui.editPath});
                Navigate(new Selectable[]{ui.close,ui.previous,ui.next,ui.x,ui.z,ui.speed,ui.apply,ui.insert,ui.remove});
                return PrefabUtility.SaveAsPrefabAsset(root,path).GetComponent<YachtEditorUI>();
            }
            finally{Object.DestroyImmediate(root);}
        }
        static RectTransform Rect(string name,Transform parent,float x,float y,float width,float height)
        {
            var go=new GameObject(name,typeof(RectTransform));var r=(RectTransform)go.transform;r.SetParent(parent,false);r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(width,height);return r;
        }
        static Image Image(string name,Transform parent,float x,float y,float width,float height,Color color)
        {
            var image=Rect(name,parent,x,y,width,height).gameObject.AddComponent<Image>();image.color=color;return image;
        }
        static RectTransform Panel(string name,Transform parent,float x,float y,float width,float height)=>Image(name,parent,x,y,width,height,Background).rectTransform;
        static Text Label(Transform parent,string text,float x,float y,float width,float height,int size)
        {
            var label=Rect("Label",parent,x,y,width,height).gameObject.AddComponent<Text>();label.font=font;label.text=text;label.fontSize=size;label.color=White;label.alignment=TextAnchor.MiddleLeft;label.raycastTarget=false;return label;
        }
        static Button Button(Transform parent,string name,string text,float x,float y,float width,float height)
        {
            var image=Image(name,parent,x,y,width,height,ButtonColor);var button=image.gameObject.AddComponent<Button>();button.targetGraphic=image;var label=Label(image.transform,text,0,0,width,height,16);label.alignment=TextAnchor.MiddleCenter;return button;
        }
        static InputField Input(Transform parent,string name,float x,float y,float width,float height,string value)
        {
            var image=Image(name,parent,x,y,width,height,Field);var input=image.gameObject.AddComponent<InputField>();input.targetGraphic=image;
            var text=Label(image.transform,value,7,0,width-14,height,16);text.supportRichText=false;input.textComponent=text;input.text=value;return input;
        }
        static void Navigate(Selectable[] controls)
        {
            for(int i=0;i<controls.Length;i++){var n=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=controls[(i+controls.Length-1)%controls.Length],selectOnDown=controls[(i+1)%controls.Length]};controls[i].navigation=n;}
        }
    }
}
