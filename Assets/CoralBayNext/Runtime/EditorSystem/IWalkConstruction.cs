using System.Collections.Generic;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    internal interface IWalkConstruction
    {
        IEnumerable<BuildingDefinition> BackpackCatalog { get; }
        BuildingDefinition FindDefinition(string id);
        string Place(Ray aim, Transform actor, BuildingDefinition definition, ref Transform firstMount, ref Vector3 firstLocal);
        string DemolitionTarget(Ray aim, Transform actor, out string name);
        void HighlightDemolition(string id);
        string Demolish(string id);
    }
}
