using UnityEngine;
using System.Collections.Generic;

namespace PearlResort
{
    internal sealed class ShoreFootpathController
    {
        readonly IslandPlay _owner;
        internal ShoreFootpathController(IslandPlay _owner) => this._owner = _owner;

        // A one-metre grid relative to the player's feet keeps the first step clear of walls.
        internal void WalkTo(Vector3 target,float reach)
        {
            _owner.route=new Stack<Vector3>();
            var start=_owner.actor.position;
            _owner.destination=start;
            var parent=new Dictionary<Vector2Int,Vector2Int>();
            var queue=new Queue<Vector2Int>();
            queue.Enqueue(Vector2Int.zero);
            parent[Vector2Int.zero]=Vector2Int.zero;
            Vector3 Point(Vector2Int p)=>start+new Vector3(p.x,0,p.y);
            while(queue.Count>0 && parent.Count<32000)
            {
                var cell=queue.Dequeue();
                var here=Point(cell);
                if(IslandPlay.Distance(here,target)<reach)
                {
                    while(cell!=Vector2Int.zero)
                    {
                        _owner.route.Push(Point(cell));
                        cell=parent[cell];
                    }
                    if(_owner.route.Count>0)_owner.destination=_owner.route.Pop();
                    return;
                }
                void Visit(Vector2Int step)
                {
                    var key=cell+step;
                    if(parent.ContainsKey(key))return;
                    parent.Add(key,cell);
                    var point=Point(key);
                    if(_owner.ShoreWorldFeature.Ground(point)<=-.95f)return;
                    queue.Enqueue(key);
                }
                Visit(Vector2Int.left);Visit(Vector2Int.right);
                Visit(Vector2Int.up);Visit(Vector2Int.down);
            }
            _owner.ShoreUIFeature.Toast(_owner.words.noPath);
        }
    }
}
