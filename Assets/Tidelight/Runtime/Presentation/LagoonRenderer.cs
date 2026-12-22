using UnityEngine;

namespace Tidelight
{
    [DisallowMultipleComponent,DefaultExecutionOrder(-10)]
    public sealed class LagoonRenderer : MonoBehaviour
    {
        IslandPlay owner;
        Island island;
        IslandEnvironment environment;
        internal void Initialize(Island model)
        {
            owner=GetComponent<IslandPlay>();
            island=model;
        }

        void LateUpdate()
        {
            if(!owner||!owner.Ready||island==null)return;
            environment??=new IslandEnvironment(owner);
            environment.Present(island);
        }

        void OnDisable()
        {
            environment?.Dispose();
            environment=null;
        }
    }
}
