using System;
using System.IO;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 static int[][] walkCatalog=>ItemSystem.WalkSections;
 static string[] walkSectionNames {get{var names=new System.Collections.Generic.List<string>();for(int i=0;i<ItemSystem.SectionNames.Length;i++)if(i!=(int)CatalogSection.Presets)names.Add(ItemSystem.SectionNames[i]);return names.ToArray();}}
 static string WalkSymbol(int kind)=>ItemSystem.Symbol(kind);
 void WalkRect(Rect rect,Color color){var old=GUI.color;GUI.color=color;GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=old;}
 void SaveWalkLayout(){SaveLayout(global::Seaside.LocalizedText.Get("86309128bdb83a9a"));}
 void DrawWalkGUI(){CaptureWalkLook();
  if(title==null){title=new GUIStyle(GUI.skin.label){font=font,fontSize=25,normal={textColor=new Color(.93f,.91f,.82f)}};small=new GUIStyle(GUI.skin.label){font=font,fontSize=13,wordWrap=true,normal={textColor=new Color(.67f,.8f,.77f)}};button=new GUIStyle(GUI.skin.button){font=font,fontSize=14,fixedHeight=36};}
  var matrix=GUI.matrix;GUI.matrix=Matrix4x4.Scale(Vector3.one*UIScale);GUI.skin.font=font;float w=Screen.width/UIScale,h=Screen.height/UIScale;DrawEntrancePlacementAnchor();
  Panel(new Rect(18,16,430,86));GUI.Label(new Rect(34,27,400,32),global::Seaside.LocalizedText.Get("fef7e4afee18a7fb"),title);GUI.Label(new Rect(35,65,400,25),(room?ContainerName+" · "+CurrentLayerName:global::Seaside.LocalizedText.Get("eb8ae26b759dd603"))+global::Seaside.LocalizedText.Get("8e700b5246006edb"),small);
  if(!walkInventory&&!walkPaused){Panel(new Rect(w-410,16,390,88));GUI.Label(new Rect(w-385,24,365,76),walkSwimming?global::Seaside.LocalizedText.Get("db871221e79e581c"):global::Seaside.LocalizedText.Get("e4b9d07206be7a28"),small);float x=w/2,y=h/2;WalkRect(new Rect(x-8,y-1,16,2),Color.white);WalkRect(new Rect(x-1,y-8,2,16),Color.white);
   if(!string.IsNullOrEmpty(walkAimName)&&UnityEngine.InputSystem.Mouse.current!=null&&UnityEngine.InputSystem.Mouse.current.rightButton.isPressed){Panel(new Rect(x-195,y+24,390,32));GUI.Label(new Rect(x-182,y+29,364,24),walkAimName,small);}
   if(walkDeleteProgress>0){float progress=Mathf.Clamp01(walkDeleteProgress/WalkDeleteDuration);Panel(new Rect(x-155,y+65,310,48));GUI.Label(new Rect(x-140,y+67,280,24),global::Seaside.LocalizedText.Get("2e112798e58c16f5")+Mathf.RoundToInt(progress*100)+"%",small);WalkRect(new Rect(x-140,y+97,280,7),new Color(.13f,.24f,.24f));WalkRect(new Rect(x-140,y+97,280*progress,7),new Color(1,.7f,.22f));}
   string held=!string.IsNullOrEmpty(walkSlideHint)?walkSlideHint:walkEmptyHand?global::Seaside.LocalizedText.Get("85f87d445259e33d"):global::Seaside.LocalizedText.Get("ca71d258f980c858")+ResortGeometry.Names[WalkKind]+"  /  "+(walkPlacementValid?global::Seaside.LocalizedText.Get("c5976a2ed85ee7b2"):global::Seaside.LocalizedText.Get("be9d0189d07211f7"));Panel(new Rect(w/2-315,h-159,630,34));GUI.Label(new Rect(w/2-300,h-153,600,24),held,small);
  }
  if(walkInventory)DrawWalkInventory(w,h);
  
  float start=w/2-396;var slotStyle=new GUIStyle(button){fixedHeight=0,fixedWidth=0,fontSize=14,wordWrap=true,alignment=TextAnchor.MiddleCenter};
  for(int i=0;i<9;i++){float x=start+i*88;WalkRect(new Rect(x,h-114,84,78),i==walkSlot?new Color(.95f,.7f,.2f):new Color(.2f,.35f,.35f));Panel(new Rect(x+2,h-112,80,74));if(GUI.Button(new Rect(x+3,h-111,78,72),(i+1)+"  ["+WalkSymbol(walkHotbar[i])+"]\n"+(i==0?global::Seaside.LocalizedText.Get("304451fe5a34b61e"):ResortGeometry.Names[walkHotbar[i]]),slotStyle)&&walkInventory)SelectWalkSlot(i);}
  GUI.Label(new Rect(24,h-28,w-48,24),message,small);
  if(walkPaused){WalkRect(new Rect(0,0,w,h),new Color(0,.06f,.07f,.6f));Panel(new Rect(w/2-185,h/2-160,370,310));GUI.Label(new Rect(w/2-155,h/2-137,310,35),global::Seaside.LocalizedText.Get("e329df6e79007c5f"),title);
   if(GUI.Button(new Rect(w/2-155,h/2-80,310,39),global::Seaside.LocalizedText.Get("37fcbe0a3d41e4e7"),button)){walkPaused=false;walkIgnoreInputUntil=Time.unscaledTime+.2f;SetWalkCursor();}
   if(GUI.Button(new Rect(w/2-155,h/2-30,310,39),global::Seaside.LocalizedText.Get("f4dbd3fa7ee21919"),button))SetWalkInventory(true);
   if(GUI.Button(new Rect(w/2-155,h/2+20,310,39),global::Seaside.LocalizedText.Get("db36cf7932f7cc1a"),button))SaveWalkLayout();
   if(GUI.Button(new Rect(w/2-155,h/2+70,310,39),global::Seaside.LocalizedText.Get("08ce310dabaf9a6b"),button))ExitWalk();
  }
  GUI.matrix=matrix;
 }
 void DrawWalkInventory(float w,float h){
  float width=Mathf.Min(1100,w-100),x=(w-width)/2,y=120,height=h-265;Panel(new Rect(x,y,width,height));GUI.Label(new Rect(x+22,y+15,width-250,36),global::Seaside.LocalizedText.Get("4367cf857f601647"),title);
  if(GUI.Button(new Rect(x+width-190,y+17,165,36),global::Seaside.LocalizedText.Get("e99aa223a3902e53"),button))SetWalkInventory(false);
  GUI.Label(new Rect(x+24,y+57,width-48,26),global::Seaside.LocalizedText.Get("b5b3c45dc56b1d7b"),small);
  walkInventoryCategory=GUI.SelectionGrid(new Rect(x+24,y+93,width-48,70),walkInventoryCategory,walkSectionNames,4,button);
  walkInventoryCategory=Mathf.Clamp(walkInventoryCategory,0,walkSectionNames.Length-1);int[] kinds=walkCatalog[walkInventoryCategory];int columns=width>900?5:4;float cell=(width-65)/columns;int rows=Mathf.CeilToInt(kinds.Length/(float)columns);walkInventoryScroll=GUI.BeginScrollView(new Rect(x+24,y+180,width-42,height-198),walkInventoryScroll,new Rect(0,0,width-65,Mathf.Max(height-200,rows*88)));
  var card=new GUIStyle(button){fixedHeight=0,fixedWidth=0,fontSize=16,wordWrap=true,alignment=TextAnchor.MiddleCenter};for(int i=0;i<kinds.Length;i++){int kind=kinds[i];GUI.backgroundColor=walkHotbar[walkSlot]==kind?new Color(.25f,.8f,.65f):Color.white;if(GUI.Button(new Rect(i%columns*cell,i/columns*88,cell-10,76),"[ "+WalkSymbol(kind)+" ]\n"+ResortGeometry.Names[kind],card))AssignWalkSlot(kind);}GUI.backgroundColor=Color.white;GUI.EndScrollView();
 }
}
}
