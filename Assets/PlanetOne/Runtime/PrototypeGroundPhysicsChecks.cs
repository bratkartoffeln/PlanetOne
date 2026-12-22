using System.Collections;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeSmokeRunner
    {
        private IEnumerator RunGroundPhysicsChecks()
        {
            if(!controller.HasActiveSession)controller.RequestNewSession(0,"3003");
            controller.SetMenuVisible(false);controller.StartMilitaryFixture();controller.SetSimulationPaused(true);
            var game=controller.Simulation;
            var p=game.FindPlanet(1);
            var tank=p.Units.Find(u=>u.OwnerId==1 && u.Kind==UnitKind.Tank);
            p.Units.RemoveAll(u=>u!=tank);
            p.Buildings.RemoveAll(b=>b.Kind!=BuildingKind.Headquarters);
            tank.X=tank.GoalX=9;tank.Y=tank.GoalY=6;
            int rock=6*p.Width+10;
            p.Terrain[rock]=1;p.Roads[rock]=false;
            for(int x=10;x<=13;x++)
            {p.Terrain[5*p.Width+x]=PlanetEnvironment.Woodland;p.Roads[5*p.Width+x]=false;}
            controller.SetView(0);controller.SetView(1);controller.CloseContextPanel();
            yield return null;yield return null;
            var model=controller.UnitView(tank.Id);
            controller.SetSurfaceFocus(model.position);controller.SetColonyZoom(3);
            controller.SelectUnit(tank.Id);controller.CloseContextPanel();
            controller.SetSimulationPaused(false);
            yield return new WaitForSecondsRealtime(.35f);
            var suspension=model.GetComponent<GroundVehicleSuspension>();
            Require(suspension!=null && suspension.PhysicalBody!=null && !suspension.PhysicalBody.isKinematic,
                "The visible tank is supported by a dynamic PhysX chassis");
            var physical=suspension.PhysicalBody.position;
            Require(!float.IsNaN(physical.x) && physical.magnitude>1 &&
                Vector3.Distance(physical,model.GetComponent<ColonyModelAnchor>().Frame.MultiplyPoint3x4(model.position))<.15f,
                "Chassis stays close to the physical spherical surface");
            yield return Capture("ground-physics-01-before.png");
            Require(controller.RequestUnitOrder(tank.Id,CommandKind.AttackPosition,10,6),"Issue terrain attack through the normal controller");
            for(int i=0;i<1500 && p.Terrain[rock]==1;i++)
            {
                game.Step();
                if((i&7)==0)yield return null;
            }
            Require(p.Terrain[rock]==0 && GroundScenery.Changed(p,rock).RockDestroyed && game.CanTraverse(p,1,UnitKind.Tank,10,6),
                "Actual tank projectiles destroyed the obstacle and reopened its field");
            yield return null;yield return Capture("ground-physics-02-rock-impact.png");

            Require(controller.RequestUnitOrder(tank.Id,CommandKind.MoveUnit,10,6),"Enter the cleared terrain using normal pathfinding");
            for(int i=0;i<1600 && (tank.Order!=UnitOrder.Hold || HexGrid.CellAt(tank.X,tank.Y).X!=10);i++)
            {game.Step();if((i&7)==0)yield return null;}
            Require(HexGrid.CellAt(tank.X,tank.Y).X==10,"Tank crossed the cleared field");
            yield return new WaitForSecondsRealtime(.4f);
            var grid=GeodesicGrid.ForPlacement(p);
            int treeField=-1,treeCell=-1,treeIndex=-1;
            double nearest=double.MaxValue;
            for(int x=10;x<=13;x++)for(int k=0;k<PlanetEnvironment.TreesPerCell;k++)
            {
                var point=PlanetEnvironment.TreePosition(p,x,5,k);
                var direction=PlanetGeography.Direction(p,point.X,point.Y/HexGrid.RowHeight);
                int field=grid.Nearest(direction);
                double distance=direction.SquaredDistance(grid.Center(field));
                if(distance>=nearest || GroundScenery.Fallen(p,5*p.Width+x,k))continue;
                nearest=distance;treeField=field;treeCell=5*p.Width+x;treeIndex=k;
            }
            Require(treeField>=0 && System.Math.Sqrt(nearest)*PlanetGrid.SurfaceRadius(p)<.29,"Fixture has a tree within the tank's field footprint");
            var treeAt=PlanetEnvironment.TreePosition(p,treeCell%p.Width,treeCell/p.Width,treeIndex);
            controller.SetSurfaceFocus(new Vector3((float)treeAt.X,0,(float)treeAt.Y));
            var orders=game.PlanGroupMove(p,1,new[]{tank.Id},treeField);
            Require(orders.Count==1 && orders[0].GroundField==treeField,"Tank may target a tree-covered field");
            orders[0].Id=game.NextCommandId();
            Require(game.Enqueue(orders[0]),"Queue the actual forward move over a tree");
            for(int i=0;i<2200 && !GroundScenery.Fallen(p,treeCell,treeIndex);i++)
            {game.Step();if((i&3)==0)yield return null;}
            Require(GroundScenery.Fallen(p,treeCell,treeIndex),"Tank contact fells the selected physical tree");
            var fallenNormal=PlanetGeography.Direction(p,treeAt.X,treeAt.Y/HexGrid.RowHeight);
            Require(controller.FallenTrunkSupport(new Vector3((float)fallenNormal.X,(float)fallenNormal.Y,(float)fallenNormal.Z))>.08f,
                "A fallen trunk supplies a rounded physical suspension contact");
            yield return null;yield return Capture("ground-physics-03-tree-fall.png");
            yield return new WaitForSecondsRealtime(1.0f);
            int stoneCell=-1,stoneField=-1;
            nearest=double.MaxValue;
            for(int y=2;y<=9;y++)for(int x=7;x<=16;x++)
            {
                int cell=y*p.Width+x;
                if(!GroundScenery.HasLooseStone(p,cell))continue;
                var point=GroundScenery.LooseStone(p,cell);
                var direction=PlanetGeography.Direction(p,point.X,point.Y/HexGrid.RowHeight);
                int field=grid.Nearest(direction);
                double distance=direction.SquaredDistance(grid.Center(field));
                if(distance>=nearest)continue;
                nearest=distance;stoneCell=cell;stoneField=field;
            }
            Require(stoneField>=0 && System.Math.Sqrt(nearest)*PlanetGrid.SurfaceRadius(p)<.33,"Fixture has a loose stone within a vehicle footprint");
            var stoneBefore=GroundScenery.LooseStone(p,stoneCell);
            controller.SetSurfaceFocus(new Vector3((float)stoneBefore.X,0,(float)stoneBefore.Y));
            orders=game.PlanGroupMove(p,1,new[]{tank.Id},stoneField);
            Require(orders.Count==1 && orders[0].GroundField==stoneField,"A loose stone does not block the vehicle route");
            orders[0].Id=game.NextCommandId();
            Require(game.Enqueue(orders[0]),"Queue drive across the loose stone");
            for(int i=0;i<3500 && GroundScenery.LooseStone(p,stoneCell).Equals(stoneBefore);i++)
            {game.Step();if((i&3)==0)yield return null;}
            var stoneAfter=GroundScenery.LooseStone(p,stoneCell);
            Require(!stoneAfter.Equals(stoneBefore) && GroundScenery.Changed(p,stoneCell).RockMoved,
                "A real vehicle movement displaced the loose stone");
            yield return null;yield return Capture("ground-physics-04-roll.png");
            yield return new WaitForSecondsRealtime(.9f);
            stoneAfter=GroundScenery.LooseStone(p,stoneCell);

            controller.SetSurfaceFocus(model.position);
            controller.SetSimulationPaused(true);
            yield return null;yield return null;
            Require(suspension.PhysicalBody.isKinematic,"Pausing the game also freezes the physical suspension");
            Require(controller.SaveGame() && controller.LoadGame(),"Persistent landscape survives the ordinary save and load path");
            p=controller.Simulation.FindPlanet(1);
            Require(p.Terrain[rock]==0 && GroundScenery.Changed(p,rock).RockDestroyed &&
                GroundScenery.Fallen(p,treeCell,treeIndex) && GroundScenery.LooseStone(p,stoneCell).Equals(stoneAfter),
                "The destroyed rock, fallen tree and relocated stone survived loading");
            model=controller.UnitView(tank.Id);
            controller.SetColonyZoom(3);controller.SetSurfaceFocus(model.position);
            yield return null;yield return Capture("ground-physics-05-cleared.png");
        }
    }
}