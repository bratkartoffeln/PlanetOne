using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    public static partial class Definitions
    {
        public const int ProductionLookahead=2;
    }

    public sealed partial class GameSimulation
    {
        public const int ShipBuildLimit=20;

        private static int[] ShipBuildStock(int active,bool paid,List<ShipKind> queue,int capacity)
        {
            var stock=new int[Definitions.ResourceCount];
            if(active<0)return stock;
            if(!paid)Array.Copy(Definitions.Ships[active].Cost,stock,stock.Length);
            int space=capacity-Total(stock);
            if(queue!=null)
                for(int i=0;i<Math.Min(queue.Count,Definitions.ProductionLookahead);i++)
                {
                    var cost=Definitions.Ships[(int)queue[i]].Cost;
                    space-=Total(cost);
                    if(space<0)break;
                    for(int r=0;r<stock.Length;r++)stock[r]+=cost[r];
                }
            return stock;
        }

        private static int NextShipBuild(List<ShipKind> queue)
        {
            if(queue==null || queue.Count==0)return -1;
            int kind=(int)queue[0];
            queue.RemoveAt(0);
            return kind;
        }

        private void ApplyShipBuild(SimCommand c)
        {
            bool orbital=c.Kind==CommandKind.BuildWarship || (c.Kind==CommandKind.CancelShipBuild && c.ActorId!=0);
            var port=orbital?null:FindBuilding(c.TargetId);
            var yard=orbital?ActiveShip(c.ActorId):null;
            string error;
            if(FindPlanet(c.PlanetId)==null) error="Unbekannter Planet.";
            else if(orbital ? yard==null || yard.Kind!=ShipKind.OrbitalYard || yard.OwnerId!=c.IssuerId : !PortOwned(port,c.IssuerId))
                error="Eigener Produktionsstandort benötigt.";
            else if(c.IntValue<0 || c.IntValue>=Definitions.Ships.Length || (c.IntValue>(int)ShipKind.OrbitalYard)!=orbital)
                error="Dieser Schiffstyp wird hier nicht gebaut.";
            else if(c.Kind!=CommandKind.CancelShipBuild && !HasTechnology(c.IssuerId,Definitions.Ships[c.IntValue].Required))
                error="Schiffstechnologie fehlt.";
            else if(orbital)
                error=ChangeShipBuild(c,FindPlanet(yard.TargetPlanetId),yard.Cargo,Definitions.Ships[(int)yard.Kind].Capacity-Total(yard.Cargo)-(yard.Rocket!=null && yard.Rocket.Mission==RocketMission.Yard?Total(yard.Rocket.Manifest):0),
                    ref yard.ProductionKind,ref yard.ShipQueue,ref yard.ProductionPaid,ref yard.ProductionProgress);
            else
                error=ChangeShipBuild(c,FindPlanet(port.PlanetId),port.Inventory,FreeSpace(port),
                    ref port.ShipBuildKind,ref port.ShipQueue,ref port.ShipBuildPaid,ref port.ShipBuildProgress);
            Report(c,error==null,error==null?(orbital?"InvasionOrderAccepted":"SpaceOrderAccepted"):(orbital?"InvalidInvasionOrder":"InvalidSpaceOrder"),
                error??(c.Kind==CommandKind.CancelShipBuild?"Schiffbauauftrag entfernt.":"Schiffbauauftrag angenommen."));
        }

        private static string ChangeShipBuild(SimCommand c,PlanetState planet,int[] stock,int freeSpace,
            ref int active,ref List<ShipKind> queue,ref bool paid,ref double progress)
        {
            var kind=(ShipKind)c.IntValue;
            if(c.Kind!=CommandKind.CancelShipBuild)
            {
                if(active<0) active=c.IntValue;
                else
                {
                    if(queue==null)queue=new List<ShipKind>();
                    if(queue.Count>=ShipBuildLimit-1)return "Alle 20 Schiffbauplätze sind belegt.";
                    queue.Add(kind);
                }
                return null;
            }
            int last=queue==null?-1:queue.LastIndexOf(kind);
            if(last>=0){queue.RemoveAt(last);return null;}
            if(active!=c.IntValue)return "Kein Auftrag dieses Typs vorhanden.";
            if(paid)
            {
                var def=Definitions.Ships[active];
                if(freeSpace<Total(def.Cost))return "Zu wenig Lagerplatz für die Materialrückgabe.";
                for(int r=0;r<stock.Length;r++){stock[r]+=def.Cost[r];planet.ConsumedTotals[r]-=def.Cost[r];}
                planet.Population+=def.Crew;
            }
            active=NextShipBuild(queue); paid=false; progress=0;
            return null;
        }
    }

    public static partial class SaveCodec
    {
        private static void ValidateShipQueue(List<ShipKind> queue,int active,int first,int last)
        {
            Require(queue==null || queue.Count<GameSimulation.ShipBuildLimit && (queue.Count==0 || active>=first && active<=last) &&
                queue.TrueForAll(k=>(int)k>=first && (int)k<=last),"Ungültige Schiffbauwarteschlange.");
        }
    }
}
