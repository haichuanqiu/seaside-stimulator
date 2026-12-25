using UnityEngine;

namespace PearlResort
{
    public partial class IslandPlay
    {
        float turn,handTurn;
        bool relocating;
        bool dragging;
        Vector2 dragStart;
        Vector3 dragAnchor;
        void RotateBuild()
        {
            turn=Mathf.Repeat(turn+(placement.SnapEnabled?90:15),360);
            if(placement.Moving is Plot target&&!dragging)
            {
                var plan=Place(choice,target.position,turn);
                if(!plan.Valid)turn=Mathf.Repeat(turn-(placement.SnapEnabled?90:15),360);
            }
        }
        void EditLand(Ray ray,Vector3 hit,in PlayerInputFrame input)
        {
            if(placement.Moving is Plot moving)
            {
                if(input.Primary)CancelMove();
                else
                {
                    if(!dragging)return;
                    var plane=new Plane(Vector3.up,moving.position);
                    if(!plane.Raycast(ray,out float distance)){CancelMove();return;}
                    bool moved=(input.Pointer-dragStart).sqrMagnitude>16;
                    if(!input.HeldPrimary)dragging=false;
                    if(!moved){MoveModels(moving);HidePlacement();Highlight(moving,Half(moving),"3CB5A2");return;}
                    var point=moving.position+ray.GetPoint(distance)-dragAnchor;
                    Edit(point,!dragging);
                    if(!dragging&&placement.Moving!=null)CancelMove();
                    return;
                }
            }
            Edit(TargetSurface(ray,hit),input.Primary);
            if(input.Primary&&placement.Moving is Plot selectedPlot)
            {
                var plane=new Plane(Vector3.up,selectedPlot.position);
                dragging=plane.Raycast(ray,out float distance);
                dragStart=input.Pointer;dragAnchor=ray.GetPoint(distance);
            }
        }
        void ToggleSnap()
        {
            placement.SnapEnabled=!placement.SnapEnabled;
            float basis=choice.Marine?0:placement.Frame.yaw;
            turn=placement.SnapEnabled?90*Mathf.Round((turn-basis)/90):Mathf.Repeat(turn+basis,360);
            RefreshStrip();
        }
        bool roofHidden;
        void InteriorView(bool editing)
        {
            roofHidden=editing;
            foreach(var p in data.plots)
                if(p.kind==Kind.Lobby&&p.model)
                    p.model.transform.GetChild(0).Find("WelcomePavilion/Canopy").gameObject.SetActive(!editing);
        }
        Vector3 TargetSurface(Ray ray,Vector3 ground)
        {
            float distance=Vector3.Distance(ray.origin,ground);
            var point=ground;
            foreach(var p in data.plots)
            {
                if(p.service)continue;
                if(!p.Structure&&!(data.facilities.IsFurniture(p)&&(erase||relocating||selected==Kind.Candle)))continue;
                var height=p.position.y+(p.Structure?.14f:Half(p).y*2);
                var plane=new Plane(Vector3.up,Vector3.up*height);
                if(!plane.Raycast(ray,out var t)||t>=distance||!Contains(p,ray.GetPoint(t),.07f))continue;
                distance=t;point=ray.GetPoint(t);
            }
            return point;
        }
        GameObject border;
        Renderer[] edging;
        bool building,erase;
        Vector3 focus;
        float zoom=3.2f,yaw=126,tilt=10;
        Placement placement;
        PlacementChoice choice;
        Kind selected=>choice.kind;
        Vector3 PlacementPlayer=>diving?diver:actor.position;
        Vector3 Half(Plot p)=>placement.Half(p);
        bool Contains(Plot p,Vector3 v,float extra=.02f)=>placement.Contains(p,v,extra);
        void BeginBuild(Kind k)
        {
            if(NativeStructure(k))RequestPreset(k);
            else SelectBuild(new PlacementChoice(k));
        }
        void MoveModels(Plot pose)
        {
            var root=placement.Moving;
            var delta=pose.Rotation*Quaternion.Inverse(root.Rotation);
            foreach(var item in data.plots)
            {
                if(item!=root&&!data.facilities.IsChild(item,root.id))continue;
                item.model.transform.SetPositionAndRotation(pose.position+delta*(item.position-root.position),delta*item.Rotation);
            }
        }
        internal bool CancelMove()
        {
            if(placement.Moving==null)return false;
            dragging=false;MoveModels(placement.Moving);
            placement.BeginMove(null);
            relocating=true;
            HidePlacement();
            RefreshStrip();
            return true;
        }
        internal bool CancelTool()
        {
            if(CancelMove())return true;
            if(erase){erase=false;relocating=true;HidePlacement();RefreshStrip();return true;}
            if(!HasBuildChoice)return false;
            ToggleBuildChoice(choice);
            return true;
        }

        bool HasBuildChoice=>!erase&&!relocating&&!exhausted;
        void ToggleBuildChoice(PlacementChoice item)
        {
            if(!item.Marine && NativeStructure(item.kind)){RequestPreset(item.kind);return;}
            if(!HasBuildChoice||item.kind!=choice.kind||item.item!=choice.item)
            {
                SelectBuild(item);
                return;
            }
            CancelMove();
            placedUntil=0;
            HidePlacement();
            ClearMarinePreview();
            relocating=!choice.Marine;
            exhausted=choice.Marine;
            RefreshStrip();
        }
        void SelectBuild(PlacementChoice nextChoice)
        {
            CancelMove();relocating=false;
            if(!building)
            {
                CancelGuide();
                view.Begin(diving?diveYaw:yaw,nextChoice.Marine);
                InteriorView(view.OrbitPitch>=45);
                focus=PlacementPlayer;building=true;turn=nextChoice.item==held?handTurn:0;AimPlug(null);
                Show("reticle",false);
            }
            if(nextChoice.Marine!=choice.Marine)
            {
                view.Begin(view.OrbitYaw,nextChoice.Marine);
                focus.y=nextChoice.Marine?Mathf.Max(-15,Ground(focus)):Mathf.Max(0,Ground(focus));
                turn=nextChoice.item==held?handTurn:0;
            }
            ClearMarinePreview();
            SyncPointer();
            if(border)border.SetActive(false);
            fishing=0;
            floatBob.SetActive(false);
            exhausted=false;choice=nextChoice;erase=false;placedUntil=0;route?.Clear();destination=actor.position;
            Destroy(preview);
            preview=choice.Marine?null:Make(new Plot{kind=selected});
            if(preview)preview.SetActive(false);
            if(!grid)
            {
                edging=new Renderer[4];
                border=new GameObject("Footprint"); border.transform.SetParent(transform);
                for(int j=0;j<4;j++)
                    edging[j]=Shape(border.transform,Vector3.zero,Vector3.one,"3CB5A2").GetComponent<Renderer>();
                Shape(border.transform,Vector3.zero,Vector3.zero,"E55E42");
                grid=new GameObject("Placement grid"); grid.transform.SetParent(transform);
                for(int i=-6;i<=6;i++)
                {
                    Shape(grid.transform,new Vector3(2*i,0,0),new Vector3(.04f,.04f,24),"FFE8BB");
                    Shape(grid.transform,new Vector3(0,0,2*i),new Vector3(24,.04f,.04f),"FFE8BB");
                }
            }
            HidePlacement();
            Show("marker",false);
            Label("hint","");Show("tools",false);
            Show("strip",true);Show("act",false);Show("notice",false);
            RefreshStrip();
        }
        internal void EndBuild()
        {
            ClearMarinePreview();
            CancelMove();relocating=false;InteriorView(false);
            building=false;pointerMode=false;SyncPointer();
            Destroy(grid);Destroy(preview);Destroy(border);
            grid=preview=border=null;
            if(!away){if(diving)SwimView();else CameraPose(true);}
            Show("tools",true);
            Show("strip",false);
            if(guestNotice!=null){Toast(guestNotice);guestNotice=null;}
            Save();
        }
        // Scenery stays in the scene and comes back when the footprint is cleared.
        void RefreshRocks()
        {
            foreach(Transform t in land.Find("Shore grove") ?? land)
            {
                if(!t.name.StartsWith("reef-rock-")) continue;
                bool occupied=data.plots.Exists(p=>p.kind!=Kind.Shell && Contains(p,t.position,1.1f));
                t.gameObject.SetActive(!occupied);
            }
        }
        bool HandPlanting=>!Leading&&!building&&!diving&&(held==Item.Seed||held==Item.Coconut);
        Vector3 HandHit()
        {
            var ray=eye.ViewportPointToRay(new Vector3(.5f,.5f));
            var at=actor.position+Quaternion.Euler(0,yaw,0)*Vector3.forward*2.4f;
            if(beach.Raycast(ray,out var h,45)&&Distance(h.point,actor.position)<=4.5f&&Distance(h.point,actor.position)>1)
                at=h.point;
            return at;
        }
        void PlantFromHand()
        {
            if(!HandPlanting||modal)return;
            var result=Place(new PlacementChoice(held),HandHit(),0);
            if(result.Valid)PlayGather(result.plot,"pickup");
        }
        Placement.Plan Place(PlacementChoice request,Vector3 hit,float rotation,Reef support=null)
        {
            bool moved=placement.Moving!=null;
            var pending=data.facilities.Pending;
            var result=placement.Commit(request,hit,rotation,PlacementPlayer,support);
            if(!result.Valid){Toast(result.reason);return result;}
            if(moved)
            {
                foreach(var p in data.plots)
                    if(p==result.plot||data.facilities.IsChild(p,result.plot.id))
                        p.model.transform.SetPositionAndRotation(p.position,p.Rotation);
                PlantCover();RefreshRocks();RecoverPlayer();
                Save();relocating=true;HidePlacement();RefreshStrip();return result;
            }
            if(result.reef!=null)
            {
                ClearMarinePreview();
                DrawReef(result.reef);
                if(support!=null&&support.Dirty(Garden.dawn))DrawReef(support);
            }
            else if(result.plot.kind==Kind.Dinner)
            {
                var plan=data.facilities.Plan(pending);
                int missing=System.Array.FindIndex(plan.slots,id=>data.facilities.Get(id)==null);
                if(missing<0)EndBuild();
                else SelectBuild(new PlacementChoice(data.facilities.Example(plan,missing)));
                Toast(missing<0?"蓝图布置完成":words.desk.planPlaced);
            }
            else
            {
                FinishPlot(result.plot);
                data.facilities.Placed(result.plot);
                foreach(var p in data.plots)if(!p.service&&!p.model)p.model=Make(p);
                if(building)InteriorView(view.OrbitPitch>=45);
                RecoverPlayer();
                if(building&&data.facilities.Owner(result.plot) is Facility dinner&&dinner.kind==Kind.Dinner)
                {
                    int missing=System.Array.FindIndex(dinner.slots,id=>data.facilities.Get(id)==null);
                    if(missing>=0)
                    {
                        var next=data.facilities.Example(dinner,missing);
                        if(selected!=next)SelectBuild(new PlacementChoice(next));
                    }
                    else {EndBuild();Toast("蓝图布置完成");}
                }
            }
            if(request.kind!=Kind.Dinner&&(result.reef==null||result.reef.Rack||result.reef.stage==ReefStage.Base))RollEcho();
            Save();
            if(building)
            {
                exhausted=request.Marine&&Quantity(request.item)==0;
                RefreshStrip();
            }
            return result;
        }
        void RecoverPlayer()
        {
            if(diving||!data.facilities.Blocks(actor.position))return;
            if(!data.facilities.recovery.TryStand(actor.position,out var point))point=spawn;
            actor.position=destination=Surface(point);route?.Clear();
        }
        void FinishPlot(Plot p)
        {
            foreach(var shell in data.plots.FindAll(q=>q.kind==Kind.Shell&&Contains(p,q.position)))
            {
                data.plots.Remove(shell);
                Destroy(shell.model);
                if(shell.conch>0)
                {
                    data.conches+=shell.conch;
                    ShowGain(Gain.Conch,shell.conch,Item.Empty);
                }
                else {data.shells++;Receive(Gain.Shell);}
            }
            p.model=Make(p);
            RefreshRocks();
            placedUntil=Time.unscaledTime+1.25f;lastPlaced=p.position;

        }
        Reef ghost;
        bool exhausted;
        void HideMarinePreview()
        {
            legal=false;
            if(ghost!=null&&ghost.view)ghost.view.SetActive(false);
        }
        void ClearMarinePreview()
        {
            HideMarinePreview();
            if(ghost!=null&&ghost.view)Destroy(ghost.view);
            ghost=null;
        }
        void ShowMarinePreview(Placement.Plan plan,float rotation)
        {
            if(!plan.Valid){HideMarinePreview();return;}
            var r=plan.reef;
            float angle=Mathf.Repeat(r.yaw+rotation,360);
            if(ghost==null||ghost.id!=r.id||ghost.stage!=r.stage||ghost.cleaned!=r.cleaned)
            {
                ClearMarinePreview();
                // Separate plugs and renderers keep previews out of inventory and hit detection.
                ghost=new Reef{stage=r.stage,form=r.form,stock=r.stock,age=r.age,cleaned=r.cleaned,
                    id=r.id,seed=r.seed,pos=plan.point,yaw=angle};
                DrawReef(ghost,true);
            }
            if(ghost.pos!=plan.point||ghost.yaw!=angle)
            {
                ghost.pos=plan.point;
                ghost.yaw=angle;
                ghost.view.transform.SetPositionAndRotation(plan.point,Quaternion.Euler(0,angle,0));
            }
            ghost.view.SetActive(true);
            legal=true;
        }
        void HidePlacement()
        {
            HideMarinePreview();
            if(preview)preview.SetActive(false);
            grid.SetActive(false);border.SetActive(false);
            Label("hint","");
        }
        void Highlight(Plot p,Vector3 h,string color)
        {
            border.SetActive(true);
            border.transform.SetPositionAndRotation(p.position+Vector3.up*.22f,p.Rotation);
            for(int j=0;j<4;j++)
            {
                var edge=edging[j];
                float sign=j%2==0?1:-1;
                edge.transform.localPosition=j<2?new Vector3(sign*h.x,0,0):new Vector3(0,0,sign*h.z);
                edge.transform.localScale=j<2?new Vector3(.13f,.14f,2*h.z):new Vector3(2*h.x,.14f,.13f);
                edge.sharedMaterial=paints[color];
            }
        }
        void Dismantle(Plot target,bool click)
        {
            var d=designs[(int)target.kind];
            var removed=data.plots.FindAll(q=>q==target||data.facilities.IsChild(q,target.id));
            int refund=0;
            foreach(var member in removed)refund+=designs[(int)member.kind].cost;
            if(target.kind==Kind.Lobby)refund-=designs[(int)Kind.Counter].cost;
            if(target.kind==Kind.Room)refund-=designs[(int)Kind.Bed].cost+designs[(int)Kind.Lantern].cost;
            Label("hint",target.Plant?words.removePlant:string.Format(words.refund,d.label,refund)
                +(removed.Count>1?string.Format(words.desk.children,removed.Count-1):""));
            if(click)
            {
                if(target.kind==Kind.Flower){data.seeds++;Receive(Gain.Seed);}
                if(target.kind==Kind.Palm){data.coconuts++;Receive(Gain.Coconut);}
                if(refund>0){data.money+=refund;Receive(Gain.Money,refund);}
                foreach(var p0 in removed){data.plots.Remove(p0);Destroy(p0.model);}
                data.facilities.Removed(removed);
                if(target.Plant)PlantCover();
                RefreshRocks();RefreshStrip();Save();
            }
            if(click)Label("hint","");
        }
        void Edit(Vector3 at,bool click,Reef support=null)
        {
            if(erase||relocating)
            {
                if(click)HidePlacement();
                var target=data.plots.Find(q=>q.kind==Kind.Candle&&Contains(q,at,.14f))
                    ??data.plots.Find(q=>data.facilities.IsFurniture(q)&&Contains(q,at))
                    ??data.plots.Find(q=>q.kind!=Kind.Shell&&Contains(q,at));
                if(target==null){HidePlacement();return;}
                if(target.service){HidePlacement();Label("hint","按 Esc 返回漫游，再按 B 编辑建筑");return;}
                var d=designs[(int)target.kind];
                if(relocating)
                {
                    Label("hint",words.desk.move+"  "+d.label);
                    if(click)
                    {
                        HidePlacement();
                        Destroy(preview);preview=null;
                        choice=new PlacementChoice(target.kind);
                        relocating=false;placedUntil=0;
                        placement.BeginMove(target);
                        turn=target.yaw-(placement.SnapEnabled?data.facilities.Get(target.parentId)?.yaw??0:0);
                        RefreshStrip();
                        Highlight(target,Half(target),"3CB5A2");
                    }
                    return;
                }
                Dismantle(target,click);
                return;
            }
            if(exhausted){HidePlacement();return;}
            var plan=placement.Evaluate(choice,at,turn,PlacementPlayer,support);
            if(choice.Marine)
            {
                grid.SetActive(false);border.SetActive(false);
                ShowMarinePreview(plan,turn);
                Label("hint",plan.reason);
                if(click&&plan.Valid)Place(choice,at,turn,support);
                return;
            }
            var p=plan.plot;
            var h=Half(p);
            if(Time.unscaledTime<placedUntil && Distance(p.position,lastPlaced)<.1f)
            {
                Label("hint",words.planted+designs[(int)selected].label);
                return;
            }
            var reason=plan.reason;
            if(placement.Moving!=null)MoveModels(p);
            else
            {
                preview.SetActive(reason.Length==0);
                preview.transform.SetPositionAndRotation(p.position,p.Rotation);
            }
            Highlight(p,h,reason.Length==0?"3CB5A2":"E55E42");
            grid.SetActive(placement.SnapEnabled);
            if(placement.SnapEnabled)
            {
                var frame=placement.Frame;
                grid.transform.SetPositionAndRotation(p.position+Vector3.up*.045f,frame.Basis);
                grid.transform.localScale=Vector3.one*(frame.step/2);
            }
            Label("hint",reason);
            if(click && reason.Length==0)
            {
                Place(choice,at,turn,support);
                if(preview)preview.SetActive(false);
                if(border)border.SetActive(false);
            }
        }
    }
}
