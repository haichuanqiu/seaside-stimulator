using System;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public static class SlidePathOperations
    {
        public static void Apply(BuildingSession session, string id, int index, Vector3 position, float width)
        {
            session.Execute("编辑滑梯路径", document =>
            {
                var slide = (SlideNode)document.Require(id);
                slide.points[index] = position;
                slide.width = width;
            });
        }

        public static int Insert(BuildingSession session, string id, int index)
        {
            session.Execute("插入滑梯节点", document =>
            {
                var points = ((SlideNode)document.Require(id)).points;
                if (points.Count >= 24) throw new InvalidOperationException("最多 24 个节点。");
                var next = index + 1 < points.Count ? points[index + 1] : points[index] + new Vector3(3, -.5f, 0);
                points.Insert(index + 1, (points[index] + next) * .5f);
            });
            return index + 1;
        }

        public static int Remove(BuildingSession session, string id, int index)
        {
            session.Execute("删除滑梯节点", document =>
            {
                var points = ((SlideNode)document.Require(id)).points;
                if (points.Count <= 2) throw new InvalidOperationException("至少保留两个节点。");
                points.RemoveAt(index);
            });
            return Mathf.Min(index, ((SlideNode)session.Document.Require(id)).points.Count - 1);
        }

        public static void MovePoint(BuildingSession session, string id, int index, Vector3 position)
        {
            session.Execute("拖动滑梯节点", document => ((SlideNode)document.Require(id)).points[index] = position);
        }
    }
}
