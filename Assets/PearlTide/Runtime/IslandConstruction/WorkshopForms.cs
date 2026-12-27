using System;
using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
{
    // Forms only seed editable geometry. They add no new building save types.
    internal enum WorkshopForm { Default, Run, Bend, Court, Oval, Round }
    internal static class WorkshopForms
    {
        internal static bool IsCourt(WorkshopForm form)=>form is WorkshopForm.Court or WorkshopForm.Oval or WorkshopForm.Round;
        internal static readonly WorkshopForm[] Courts={WorkshopForm.Court,WorkshopForm.Oval,WorkshopForm.Round};
        internal static readonly WorkshopForm[] Slides={WorkshopForm.Run,WorkshopForm.Bend};
        public static string Label(WorkshopForm form)=>form switch {
            WorkshopForm.Run=>"直道滑梯",WorkshopForm.Bend=>"双弯滑梯",
            WorkshopForm.Court=>"方形下沉庭",WorkshopForm.Oval=>"椭圆下沉庭",
            WorkshopForm.Round=>"圆形下沉庭",_=>null
        };
        public static void Apply(BuildingDocument document,string id,WorkshopForm form)
        {
            if(document.Require(id) is SlideNode slide)
            {
                var top=slide.path.GetControlPoints()[0];
                var end=form==WorkshopForm.Run?new Vector3(10,-1.6f,0):new Vector3(14,-1.6f,0);
                var controls=form==WorkshopForm.Run?
                    new[]{top,top+3*Vector3.right,end-3*Vector3.right,end}:
                    new[]{top,top+3*Vector3.right,Vector3.zero,new Vector3(7,.6f,3),Vector3.zero,end-3*Vector3.right,end};
                slide.path.SetControlPoints(controls);
                BezierStairNode.SimplifyControls(controls,slide.path,true,true);
                slide.path.SetControlPoints(controls);
                return;
            }
            throw new InvalidOperationException("需要先选中滑梯。");
        }
    }
}
