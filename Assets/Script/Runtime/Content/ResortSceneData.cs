using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 [Serializable]
 public class Item {
  [NonSerialized] public int sourcePresetId=-1,sourceItemIndex=-1;
  [NonSerialized] public bool buildingGroup;
  public string aiPartId,aiBlueprintFixtures,aiBlueprintFixtureState;public List<HouseBlueprintSpace> aiSpaces=new List<HouseBlueprintSpace>();public List<string> aiRoofSpaces;
  public bool generatedHouse;public string generatedHouseName,generator;public Vector3 generatedStair;
  public string primitiveType,primitiveColor,primitiveName;public Vector3 primitiveAngles,primitiveScale=Vector3.one;
  public AssemblyPreset assembly;
  public string uid,preset;[NonSerialized] public string owner;
  [NonSerialized] public int storey;
  [NonSerialized] BuildingData building;
  public BuildingData Building {get=>building??(building=new BuildingData{baseStorey=0});set=>building=value;}
  public int baseStorey {get=>Building.baseStorey;set=>Building.baseStorey=value;}
  public List<Storey> storeys {get=>Building.storeys;set=>Building.storeys=value;}
  public List<FloorOverride> floorOverrides {get=>Building.floorOverrides;set=>Building.floorOverrides=value;}
  public List<StoreyStructure> structures {get=>Building.structures;set=>Building.structures=value;}
  public List<WindowOpening> windows {get=>Building.openings;set=>Building.openings=value;}
  public List<InteriorWallData> interiorWalls {get=>Building.partitions;set=>Building.partitions=value;}
  public List<RoomBlock> blocks {get=>Building.roomBlocks;set=>Building.roomBlocks=value;}
  public List<RoomPlanLoosePoint> roomPlanLoosePoints {get=>Building.roomPlanLoosePoints;set=>Building.roomPlanLoosePoints=value;}
  public Vector3 baseFloorOffset {get=>Building.baseFloorOffset;set=>Building.baseFloorOffset=value;}
  public Vector3 roofLayerOffset {get=>Building.roofLayerOffset;set=>Building.roofLayerOffset=value;}
  public Vector2 planarScale=Vector2.one;
  public float heightScale=1;
  [NonSerialized] public int area;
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
  public float boardwalkLength;
  public float scale=1;
  public ItemProperties properties=new ItemProperties();
  public List<string> controllerData=new List<string>();
 }
 [Serializable]
 public class Layout {
  public int version=1;
  public Group root=new Group{id="root",name=global::Seaside.LocalizedText.Get("e25c462c67f6bc1c")};
  public YachtRoute yachtRoute;
  [NonSerialized] public SceneHierarchy hierarchy;
  [NonSerialized] public List<Item> items=new List<Item>();
  public List<int> hotbar=new List<int>();
  public int hotbarSlot;
 }
 [Serializable]
 public class Group {
  public string id,name="\u7ec4\u5408",role="normal";
  public bool isBuilding;
  public int typeId=-1,storey;
  public Vector3 position,angles,scale=Vector3.one;
  public Item presentation;
  public BuildingData building;
  public List<Group> groups=new List<Group>();
  public List<Item> items=new List<Item>();
 }
 [Serializable]
 class Placed {
  public Item data;
  public GameObject go;
 }
}
}
