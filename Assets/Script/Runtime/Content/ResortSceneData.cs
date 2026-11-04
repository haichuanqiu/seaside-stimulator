using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 [Serializable]
 public class Item {
  [NonSerialized] public int sourcePresetId=-1,sourceItemIndex=-1;
  public string aiPartId,aiBlueprintFixtures,aiBlueprintFixtureState;public List<HouseBlueprintSpace> aiSpaces=new List<HouseBlueprintSpace>();public List<string> aiRoofSpaces;
  public List<RoomPlanLoosePoint> roomPlanLoosePoints=new List<RoomPlanLoosePoint>();
  public bool generatedHouse,allowEmptyBuilding,platformDetached,seaPlatform;public string generatedHouseName;public Vector3 generatedStair;
  public AssemblyPreset assembly;
  public string uid,owner,preset;
  public bool contentsDetached,roofsDetached,roofLayered;
  public Vector3 roofShape;
  public int roofCorners=8;
  public int storey,baseStorey;
  public List<Storey> storeys=new List<Storey>();
  public List<FloorOverride> floorOverrides=new List<FloorOverride>();
  public List<StoreyStructure> structures=new List<StoreyStructure>();
  public Vector2 planarScale=Vector2.one;
  public int area;
  public int kind;
  public int routeLeg=1;public bool sailing;
  public Vector3 position;
  public float rotation;
  public List<BezierKey> bezierKeys=new List<BezierKey>();
  public bool anchorsFromEnd;
  public float anchorPhase=.5f;
  public bool demoEntranceConnected;
  public string branchParent,branchEndEntrance;
  public int branchSegment,branchSide;
  public float branchT;
  public float pathWidth=3;
  public bool entranceInitialized;
  public Vector3 baseFloorOffset,roofLayerOffset;
  public float boardwalkLength;
  public float scale=1;
  public float lightRange=3.5f;
  public List<WindowOpening> windows=new List<WindowOpening>();
  public List<InteriorWallData> interiorWalls=new List<InteriorWallData>();
  public List<RoomBlock> blocks=new List<RoomBlock>();
 }
 [Serializable]
 public class Layout {
  public int version;
  public SceneHierarchy hierarchy;
  public YachtRoute yachtRoute;
  public List<Item> items=new List<Item>();
  public List<int> hotbar=new List<int>();
  public int hotbarSlot;
 }
 [Serializable]
 class Placed {
  public Item data;
  public GameObject go;
 }
}
}
