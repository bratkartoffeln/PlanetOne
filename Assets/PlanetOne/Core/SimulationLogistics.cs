using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    public sealed partial class GameSimulation
    {
        private void PlanDeliveries(PlanetState p)
        {
            if(p.OwnerId==0)return;
            var headquarters = p.Buildings.Find(b => b.Kind == BuildingKind.Headquarters && b.Built && !b.Deconstructing);
            int food=(int)ResourceKind.Food,desiredFood=Math.Max(24,p.Population*2);
            if (headquarters!=null && desiredFood-headquarters.Inventory[food]-headquarters.ReservedIncoming[food]>=Definitions.CourierCapacity)
                PlanInput(p,headquarters,food,desiredFood);
            foreach (var target in p.Buildings)
            {
                if (BuildingOwner(p,target)!=p.OwnerId || !target.Built || !target.Enabled || target.Deconstructing) continue;
                var definition = Definitions.Get(target.Kind);
                PlanSpaceInputs(p, target);
                if (target.Kind == BuildingKind.Workshop)
                {
                    int needed = WorkshopPartsNeeded(p,target);
                    if (needed > 0) PlanInput(p,target,(int)ResourceKind.Parts,needed + target.ReservedOutgoing[(int)ResourceKind.Parts]);
                }
                if(target.Kind==BuildingKind.JumpGate && OtherSystem==null && !State.GateProjects.Exists(g=>g.BuildingId==target.Id&&g.Complete)) for(int r=0;r<Definitions.ResourceCount;r++) if(Definitions.GateComponents[r]>0)PlanInput(p,target,r,Definitions.GateComponents[r]);
                if (target.RecruitKind >= 0)
                {
                    var desired=new int[Definitions.ResourceCount];
                    if(!target.RecruitPaid)
                    {
                        desired=Definitions.Get((UnitKind)target.RecruitKind).Cost;
                        PlanProductionInputs(p,target,desired);
                    }
                    if(target.RecruitQueue!=null)
                        for(int i=0;i<Math.Min(Definitions.ProductionLookahead,target.RecruitQueue.Count);i++)
                        {
                            var cost=Definitions.Get(target.RecruitQueue[i]).Cost;
                            for(int r=0;r<desired.Length;r++)desired[r]+=cost[r];
                            PlanProductionInputs(p,target,desired);
                        }
                }
                if (target.Kind == BuildingKind.MilitaryDepot || target.Kind == BuildingKind.OrbitalBattery || Definitions.IsTower(target.Kind))
                {
                    PlanInput(p, target, (int)ResourceKind.Food, 8);
                    PlanInput(p, target, (int)ResourceKind.Parts, target.Kind == BuildingKind.MilitaryDepot ? 24 : 8);
                }
                for (int r = 0; r < Definitions.ResourceCount; r++)
                    if (definition.Inputs[r] > 0) PlanInput(p, target, r, definition.Inputs[r] * 3);
            }
            foreach (var source in p.Buildings)
            {
                if (source.Kind==BuildingKind.JumpGate && !source.Deconstructing) continue;
                if (BuildingOwner(p,source)!=p.OwnerId || !source.Deconstructing && (!source.Built || IsStorage(source))) continue;
                var definition = Definitions.Get(source.Kind);
                for (int r = 0; r < Definitions.ResourceCount; r++)
                {
                    if (!source.Deconstructing && definition.Outputs[r] == 0) continue;
                    int amount = Math.Min(Definitions.CourierCapacity, source.Inventory[r] - source.ReservedOutgoing[r]);
                    if (source.Kind == BuildingKind.Workshop && r == (int)ResourceKind.Parts && !source.Deconstructing)
                        amount = Math.Min(amount,FreeSupplyStock(p,p.OwnerId,source,r));
                    bool lastGasBatch=source.Kind==BuildingKind.GasExtractor && p.AtmosphericHydrogen==0 && !source.CycleActive;
                    if (amount < (source.Deconstructing || lastGasBatch ? 1 : 4)) continue;
                    foreach (var target in p.Buildings)
                    {
                        if (BuildingOwner(p,target)!=p.OwnerId || !target.Built || target.Deconstructing || !IsStorage(target) || target.Id == source.Id ||
                            FreeSpace(target) <= 0 || FindPath(p, source, target) == null) continue;
                        int targetNeed = StorageTarget(p, r) - target.Inventory[r] - target.ReservedIncoming[r];
                        if (source.Deconstructing) targetNeed = FreeSpace(target);
                        int shipped = Math.Min(amount, Math.Min(FreeSpace(target), targetNeed));
                        if (shipped <= 0) continue;
                        ReserveDelivery(p, source, target, r, shipped);
                        break;
                    }
                }
            }
        }

        private static int StorageTarget(PlanetState planet, int resource)
        {
            switch ((ResourceKind)resource)
            {
                case ResourceKind.Food: return Math.Max(24, planet.Population * 2);
                case ResourceKind.Ore: return 32;
                case ResourceKind.Metal: return 80;
                case ResourceKind.Parts: return 40;
                default: return 16;
            }
        }

        private static int WorkshopPartsNeeded(PlanetState p, BuildingState station)
        {
            int parts = 0;
            foreach (var u in p.Units)
                if (!u.Destroyed && u.Order == UnitOrder.WorkshopService && u.TargetId == station.Id)
                    parts += (int)Math.Ceiling((Definitions.Get(u.Kind).Health-u.Health)/Definitions.RepairPerPart);
            return Math.Min(parts,Definitions.CourierCapacity);
        }

        public static int FreeSupplyStock(PlanetState planet, int owner, BuildingState source, int resource)
        {
            if (source.Destroyed || BuildingOwner(planet,source) != owner || (!source.Built && !source.Deconstructing)) return 0;
            if (!source.Deconstructing && !IsStorage(source) && source.Kind != BuildingKind.Spaceport &&
                Definitions.Get(source.Kind).Outputs[resource] == 0) return 0;
            int retained = source.Kind == BuildingKind.Workshop && !source.Deconstructing && resource == (int)ResourceKind.Parts
                ? WorkshopPartsNeeded(planet,source) : 0;
            return Math.Max(0, source.Inventory[resource] - source.ReservedOutgoing[resource] - retained);
        }

        public static int FreeBuildingStock(PlanetState planet, int owner, int resource, BuildingState site = null)
        {
            int available = 0;
            foreach (var source in planet.Buildings)
                if (IsStorage(source) && source.Built && !source.Deconstructing &&
                    (site == null || FindPath(planet,source,site) != null))
                    available += FreeSupplyStock(planet,owner,source,resource);
            return available;
        }

        public static int[] RecruitmentSupply(PlanetState planet,BuildingState producer)
        {
            var supply=new int[Definitions.ResourceCount];
            int owner=BuildingOwner(planet,producer);
            for(int r=0;r<supply.Length;r++)
                supply[r]=Math.Max(0,producer.Inventory[r]-producer.ReservedOutgoing[r])+producer.ReservedIncoming[r];
            foreach(var source in planet.Buildings)
            {
                if(source==producer)continue;
                bool connected=false;
                for(int r=0;r<supply.Length;r++)
                {
                    int free=FreeSupplyStock(planet,owner,source,r);
                    if(free==0)continue;
                    if(!connected && FindPath(planet,source,producer)==null)break;
                    connected=true;supply[r]+=free;
                }
            }
            return supply;
        }

        private void PlanInput(PlanetState p, BuildingState target, int resource, int desired)
        {
            int needed = Math.Min(desired - target.Inventory[resource] - target.ReservedIncoming[resource], FreeSpace(target));
            if (needed <= 0) return;
            foreach (var source in p.Buildings)
            {
                if (source.Id == target.Id) continue;
                int available = FreeSupplyStock(p, BuildingOwner(p,target), source, resource);
                int amount = Math.Min(needed, Math.Min(available, Definitions.CourierCapacity));
                if (amount <= 0 || FindPath(p, source, target) == null) continue;
                ReserveDelivery(p, source, target, resource, amount);
                needed -= amount;
                if (needed <= 0) break;
            }
        }

        private void PlanProductionInputs(PlanetState p,BuildingState producer,int[] desired)
        {
            for(int r=0;r<desired.Length;r++)
                if(desired[r]>0)PlanInput(p,producer,r,desired[r]+producer.ReservedOutgoing[r]);
        }

        private void ReserveDelivery(PlanetState planet, BuildingState source, BuildingState target, int resource, int amount)
        {
            source.ReservedOutgoing[resource] += amount;
            target.ReservedIncoming[resource] += amount;
            var pending=planet.Deliveries.Find(o=>o.SourceId==source.Id && o.TargetId==target.Id && (int)o.Resource==resource);
            if(pending!=null){pending.Amount+=amount;return;}
            planet.Deliveries.Add(new DeliveryOrder { Id = State.NextEntityId++, SourceId = source.Id,
                TargetId = target.Id, Resource = (ResourceKind)resource, Amount = amount });
        }

        private void DispatchDeliveries(PlanetState p)
        {
            foreach(var building in p.Buildings)
            {
                if(IsStorage(building))OpenGarage(building);
                // Old saves may still own vehicles at a factory. Move them to a real depot.
                else if(building.Couriers!=null)
                { EvacuateGarage(p,building);if(building.Couriers.Count==0)building.Couriers=null; }
            }
            p.Deliveries.Sort((a, b) =>
            {
                int comparison = DeliveryPriority(p, b).CompareTo(DeliveryPriority(p, a));
                return comparison != 0 ? comparison : a.Id.CompareTo(b.Id);
            });
            for (int i = 0; i < p.Deliveries.Count; i++)
            {
                var order = p.Deliveries[i];
                var source = p.Buildings.Find(b => b.Id == order.SourceId);
                var target = p.Buildings.Find(b => b.Id == order.TargetId);
                if(source.AccessBlocked || target.AccessBlocked)
                {
                    source.ReservedOutgoing[(int)order.Resource]-=order.Amount;
                    target.ReservedIncoming[(int)order.Resource]-=order.Amount;
                    p.Deliveries.RemoveAt(i--);continue;
                }
                if(CargoDirectionBusy(p,order))continue;
                var path = FindPath(p, source, target);
                if (path == null) continue;
                BuildingState home;
                long courier=ChooseCourier(p,source,out home);
                if(courier==0)continue;
                bool collect=home.Id!=source.Id;
                if(collect){path=FindPath(p,home,source);if(path==null)continue;}
                var trip=new ShipmentState(p) { Id=State.NextEntityId++,CourierId=courier,HomeId=home.Id,Airborne=PlanetEnvironment.Airborne(p) };
                BeginCargoLeg(trip,order,path,collect);
                p.Shipments.Add(trip);
                if(order.Amount==0){p.Deliveries.RemoveAt(i);i--;}
            }
        }

        private static bool CargoDirectionBusy(PlanetState planet,DeliveryOrder order)
        {
            return planet.Shipments.Exists(s=>s.Amount>0 && !IsConstructionVehicle(s) &&
                (s.SourceId==order.SourceId || s.TargetId==order.TargetId));
        }

        private static void BeginCargoLeg(ShipmentState trip,DeliveryOrder order,List<GridCell> path,bool collect)
        {
            trip.SourceId=order.SourceId;trip.TargetId=order.TargetId;trip.Resource=order.Resource;
            trip.Amount=Math.Min(order.Amount,Definitions.CourierCapacity);order.Amount-=trip.Amount;
            trip.Path=path;trip.DistanceTravelled=0;trip.Phase=ShipmentPhase.Loading;trip.PhaseProgress=0;
            trip.ApproachingSource=collect;trip.RouteBlocked=false;trip.RoadEntryCentered=false;trip.PassingOffset=0;
            trip.Traffic=new GroundTrafficState{Docked=true};
        }

        private static int DeliveryPriority(PlanetState p, DeliveryOrder order)
        {
            var target = p.Buildings.Find(b => b.Id == order.TargetId);
            if (target.Kind==BuildingKind.Headquarters && order.Resource==ResourceKind.Food &&
                target.Inventory[(int)ResourceKind.Food]<Math.Max(12,p.Population/2)) return 100;
            return target.Priority * 10 + (target.Built ? 0 : 2);
        }

        private void TickShipments(PlanetState p)
        {
            // Older admitted jobs enter a newly cleared crossing before fresh short trips.
            // Reverse iteration still permits removal; descending storage order gives oldest first.
            p.Shipments.Sort((a,b)=>b.Id.CompareTo(a.Id));
            for (int i = p.Shipments.Count - 1; i >= 0; i--)
            {
                var shipment = p.Shipments[i];
                var source = p.Buildings.Find(b => b.Id == shipment.SourceId);
                var target = p.Buildings.Find(b => b.Id == shipment.TargetId);
                if(shipment.HomeId==0 && shipment.Phase==ShipmentPhase.Returning && source.Deconstructing)
                {
                    // An already empty vehicle in transit docks at its surviving receiver.
                    var depot=!target.Deconstructing && !target.Destroyed ? target :
                        p.Buildings.Find(b=>b.Built && !b.Deconstructing && !b.Destroyed && IsStorage(b) && BuildingOwner(p,b)==p.OwnerId);
                    if(depot!=null)
                    {
                        shipment.TargetId=source.Id;shipment.SourceId=depot.Id;target=source;source=depot;
                        ReverseCourierPath(shipment);
                    }
                }
                if(IsConstructionVehicle(shipment)&&(target.Built||target.Deconstructing||target.Destroyed||source.Deconstructing||
                    source.Destroyed||BuildingOwner(p,source)!=BuildingOwner(p,target)))ReturnConstructionVehicle(shipment);
                bool recenter=shipment.Traffic!=null && shipment.Traffic.Yielding && shipment.Traffic.YieldForId==shipment.Id &&
                    shipment.World!=null && HasSurfaceSite(source,target);
                if(!recenter && TickGroundYield(p,CourierAgent(p,shipment)))continue;
                if (IsConstructionVehicle(shipment))
                {
                    if(shipment.BuilderTurnPending && (target.Deconstructing || target.Destroyed))
                    {
                        shipment.BuilderTurnPending=false;
                        ReverseCourierPath(shipment);
                    }
                    var garage=shipment.HomeId==0?source:p.Buildings.Find(b=>b.Id==shipment.HomeId);
                    if(shipment.BuilderTurnPending && FindPath(p,target,garage)==null)
                    {HandleBlockedTrip(p,shipment,target);continue;}
                    var depot = shipment.Phase == ShipmentPhase.BuilderReturning&&!shipment.BuilderTurnPending ? garage : target;
                    if (!EnsureShipmentRoute(p, shipment, depot)) continue;
                    if (shipment.Phase == ShipmentPhase.Building) continue;
                    MoveShipment(p,shipment);
                    if (!AtRouteEnd(shipment)) continue;
                    if(shipment.BuilderTurnPending)
                    {
                        var end=GroundCourierPosition(shipment);
                        if(!UsesEdgeBerths(shipment) || !shipment.RoadEntryCentered && garage==source || !ResumeGroundTrip(p,shipment,garage,end,false))
                            shipment.ReverseDrivingPath(true);
                        shipment.DistanceTravelled=0;shipment.BuilderTurnPending=false;shipment.Traffic.Docked=true;shipment.RouteBlocked=true;
                    }
                    else if (shipment.Phase == ShipmentPhase.BuilderReturning) p.Shipments.RemoveAt(i);
                    else {shipment.Phase = ShipmentPhase.Building;shipment.PassingOffset=0;}
                    continue;
                }
                int resource = (int)shipment.Resource;
                if (shipment.Phase == ShipmentPhase.Recovering && !shipment.RecoveryReserved && FreeSpace(source) >= shipment.Amount)
                { source.ReservedIncoming[resource] += shipment.Amount; shipment.RecoveryReserved = true; }
                var destination=p.Buildings.Find(b=>b.Id==CourierDestination(shipment));
                if(shipment.ApproachingSource)
                {
                    if(!EnsureShipmentRoute(p,shipment,source))continue;
                    MoveShipment(p,shipment);
                    if(!AtRouteEnd(shipment))continue;
                    var pickup=GroundCourierPosition(shipment);
                    var outbound=FindPath(p,source,target);
                    if(outbound==null || UsesEdgeBerths(shipment) && !ResumeGroundTrip(p,shipment,target,pickup,false))
                    {shipment.ApproachingSource=false;HandleBlockedTrip(p,shipment,target);continue;}
                    if(!UsesEdgeBerths(shipment))shipment.Path=outbound;
                    shipment.DistanceTravelled=0;shipment.PassingOffset=0;
                    shipment.ApproachingSource=false;shipment.Traffic.Docked=true;shipment.PhaseProgress=0;
                    continue;
                }
                if (!EnsureShipmentRoute(p, shipment, destination)) continue;
                switch (shipment.Phase)
                {
                    case ShipmentPhase.Loading:
                        shipment.PhaseProgress += Definitions.TickSeconds * ResearchWorkRate(BuildingOwner(p,source),Technology.CargoHandling);
                        if (shipment.PhaseProgress + 0.000000001 < Definitions.TransferSeconds) break;
                        source.Inventory[resource] -= shipment.Amount;
                        source.ReservedOutgoing[resource] -= shipment.Amount;
                        source.ReservedReturnSpace += shipment.Amount;
                        shipment.Phase = ShipmentPhase.InTransit; shipment.PhaseProgress = 0;
                        break;
                    case ShipmentPhase.InTransit:
                        MoveShipment(p,shipment);
                        if (AtRouteEnd(shipment)) { shipment.Phase = ShipmentPhase.Unloading; shipment.PhaseProgress = 0; shipment.Traffic.Docked=true; }
                        break;
                    case ShipmentPhase.Unloading:
                        shipment.PhaseProgress += Definitions.TickSeconds * ResearchWorkRate(BuildingOwner(p,target),Technology.CargoHandling);
                        if (shipment.PhaseProgress + 0.000000001 < Definitions.TransferSeconds) break;
                        target.Inventory[resource] += shipment.Amount;
                        target.ReservedIncoming[resource] -= shipment.Amount;
                        source.ReservedReturnSpace -= shipment.Amount;
                        shipment.Amount = 0;
                        if(shipment.HomeId==target.Id || shipment.HomeId==0 && (source.Deconstructing || source.Destroyed)){p.Shipments.RemoveAt(i);break;}
                        var arrival=GroundCourierPosition(shipment);
                        bool continueFromBerth=UsesEdgeBerths(shipment) && (shipment.RoadEntryCentered || shipment.HomeId!=0 && shipment.HomeId!=source.Id);
                        shipment.Phase = ShipmentPhase.Returning;
                        if(!continueFromBerth || !ResumeGroundTrip(p,shipment,p.Buildings.Find(b=>b.Id==CourierDestination(shipment)),arrival,false))
                            shipment.ReverseDrivingPath(true); shipment.DistanceTravelled = 0; shipment.PhaseProgress = 0;
                        shipment.PassingOffset=0;shipment.RoadEntryCentered=false;
                        // A give-way maneuver may have joined the outbound route halfway along.
                        // The reversed suffix need not end at the original source depot.
                        shipment.RouteBlocked = true;
                        break;
                    case ShipmentPhase.Returning:
                        MoveShipment(p,shipment);
                        if (AtRouteEnd(shipment)) p.Shipments.RemoveAt(i);
                        break;
                    case ShipmentPhase.Recovering:
                        MoveShipment(p,shipment);
                        if(AtRouteEnd(shipment)){if(shipment.Traffic==null)shipment.Traffic=new GroundTrafficState();shipment.Traffic.Docked=true;}
                        if (!AtRouteEnd(shipment) || !shipment.RecoveryReserved) break;
                        shipment.PhaseProgress += Definitions.TickSeconds * ResearchWorkRate(BuildingOwner(p,source),Technology.CargoHandling);
                        if (shipment.PhaseProgress + 0.000000001 < Definitions.TransferSeconds) break;
                        source.Inventory[resource] += shipment.Amount;
                        source.ReservedIncoming[resource] -= shipment.Amount;
                        if(shipment.HomeId!=0 && shipment.HomeId!=source.Id)RecallCourier(p,shipment);
                        else p.Shipments.RemoveAt(i);
                        break;
                }
            }
        }

        private void MoveShipment(PlanetState planet,ShipmentState shipment)
        {
            if(shipment.Traffic==null)shipment.Traffic=new GroundTrafficState();
            BuildingState exit=null;
            if(shipment.Traffic.Docked && shipment.DistanceTravelled==0 && shipment.Path.Count>1)
            {
                exit=CourierEndpoint(planet,shipment,true);
                if(exit!=null && exit.Destroyed)exit=null;
                if(exit!=null && State.Tick<exit.NextCourierExitTick)return;
            }
            var mover=CourierAgent(planet,shipment);
            double budget=Definitions.CourierSpeed*Definitions.TickSeconds;
            double end=ShipmentArrivalDistance(shipment);
            double next=Math.Min(end,shipment.DistanceTravelled+CourierStep(planet,shipment));
            bool drive=!shipment.Airborne && UsesEdgeBerths(shipment);
            double desired=!drive && !shipment.Airborne && PassingTraffic(planet,shipment)?RoadLaneOffset:0;
            double lateralStep=Definitions.CourierSpeed*Definitions.TickSeconds*.5;
            double lane=shipment.PassingOffset+Math.Max(-lateralStep,Math.Min(lateralStep,desired-shipment.PassingOffset));
            var target=CourierPositionAt(shipment,next);GroundAgent blocker;
            double StepLength(SimPoint to)
            {
                if(shipment.Course!=null)return CourierCourse.Distance(planet,mover.Position,to);
                var local=PlanetGrid.SurfaceImage(planet.Width,planet.Height,mover.Position,to,out _);
                return Distance(mover.Position.X,mover.Position.Y,local.X,local.Y);
            }
            // Free courses bound the actual shoulder-to-shoulder step in AdvanceCourseTraffic.
            // Measuring the centreline from an offset hull here would spend its budget twice.
            if(!drive && StepLength(target)>budget)
            {
                double low=shipment.DistanceTravelled,high=next;
                for(int i=0;i<18;i++){double middle=(low+high)*.5;var point=CourierPositionAt(shipment,middle);if(StepLength(point)>budget)high=middle;else low=middle;}
                next=low;target=CourierPositionAt(shipment,next);
            }
            SimPoint driveFrom=default,driveTo=default;
            if(drive)
            {
                if(!AdvanceCourseTraffic(planet,shipment,budget,ref next,ref lane,out driveFrom,out driveTo,out bool plannedWait))
                {RecoverStalledCourier(planet,mover);return;}
                mover.Position=driveFrom;target=driveTo;
                if((next<end-1e-8 || lane>=.00001) && CourierCourse.Distance(planet,driveFrom,driveTo)<1e-6)
                {
                    // A zero-length step is a wait, not successful movement.
                    // Preserve the wait counter until a real displacement occurs.
                    if(!plannedWait)RecoverStalledCourier(planet,mover);
                    return;
                }
            }
            if(!GroundMoveFree(planet,mover,target,out blocker))
            {
                if(drive && blocker?.Unit?.GroundField!=null && blocker.Unit.Order==UnitOrder.Hold &&
                    shipment.Traffic.WaitTicks%20==0)
                {
                    var parked=new List<GroundAgent>();
                    foreach(var other in GroundAgents(planet))
                        if(other.Unit?.GroundField!=null && other.Unit.Order==UnitOrder.Hold &&
                            CourierCourse.Distance(planet,other.Position,mover.Position)<5 &&
                            (other.Owner==mover.Owner || CanSeeEntity(planet,mover.Owner,other.Id)))parked.Add(other);
                    var destination=planet.Buildings.Find(b=>b.Id==CourierDestination(shipment));
                    if(parked.Exists(other=>other.Id==blocker.Id) && ResumeGroundTrip(planet,shipment,destination,driveFrom,
                        IsConstructionVehicle(shipment) && destination?.Id==shipment.TargetId,parked))return;
                }
                if(!shipment.Airborne&&blocker!=null&&blocker.Shipment!=null)
                    shipment.Traffic.WaitTicks++;
                else GroundWait(planet,mover,blocker);
                return;
            }
            // The meeting planner has already allocated the shoulder for this tick.
            // Keep rolling through that curve until the other hull has passed.
            bool canPivot=shipment.YieldingToCourier==0 && shipment.PassingOffset<.00001 && lane<.00001;
            if(drive && !GroundSteering.Face(ref shipment.Steering,planet,driveFrom,driveTo,State.Tick+1,canPivot))
            {
                shipment.PreviousDrivePoint=shipment.CurrentDrivePoint=driveFrom;shipment.DrivingSampleTick=State.Tick+1;
                return;
            }
            RecordGroundTrail(planet,shipment,next,StepLength(target));
            // Reserve only a short launch interval. Traffic already on the route cannot hold this exit.
            if(exit!=null && next>0)exit.NextCourierExitTick=State.Tick+Definitions.CourierExitIntervalTicks;
            RecordGroundMove(planet,mover,target);shipment.Traffic.Docked=false;shipment.DistanceTravelled=next;
            shipment.PassingOffset=lane;
            if(drive)
            {
                shipment.PreviousDrivePoint=driveFrom;shipment.CurrentDrivePoint=driveTo;
                // The renderer sees the completed tick after AdvanceLocalTick increments it.
                shipment.DrivingSampleTick=State.Tick+1;
            }
            else shipment.DrivingSampleTick=-1;
        }

        private void RecoverStalledCourier(PlanetState planet,GroundAgent mover)
        {
            var shipment=mover.Shipment;
            shipment.Traffic.CourseRecovery=true;
            shipment.Traffic.WaitTicks=Math.Min(int.MaxValue-1,shipment.Traffic.WaitTicks)+1;
            if(shipment.Traffic.WaitTicks%6!=0)return;
            var yieldingTo=planet.Shipments.Find(s=>s.Id==shipment.YieldingToCourier);
            if(yieldingTo!=null && (yieldingTo.Traffic?.WaitTicks??0)<6)return;
            // Keep the actual shoulder position and try a detour around nearby
            // vehicles. A clear route may otherwise be restored directly.
            var destination=planet.Buildings.Find(b=>b.Id==CourierDestination(shipment));
            bool work=IsConstructionVehicle(shipment) && destination?.Id==shipment.TargetId;
            var nearby=new List<GroundAgent>();
            foreach(var other in GroundAgents(planet))
                if(other.Id!=mover.Id && other.Cargo && CourierCourse.Distance(planet,mover.Position,other.Position)<2.5)
                    nearby.Add(other);
            if(nearby.Count==0 || !ResumeGroundTrip(planet,shipment,destination,mover.Position,work,nearby))
                ResumeGroundTrip(planet,shipment,destination,mover.Position,work);
            shipment.Traffic.CourseRecovery=true;
        }

        private static bool AtRouteEnd(ShipmentState shipment)
        { return shipment.DistanceTravelled + 0.000000001 >= ShipmentArrivalDistance(shipment) &&
            (!UsesEdgeBerths(shipment) || shipment.PassingOffset<.00001); }

        public static bool IsConstructionVehicle(ShipmentState shipment)
        { return shipment.Phase == ShipmentPhase.BuilderOutbound || shipment.Phase == ShipmentPhase.Building || shipment.Phase == ShipmentPhase.BuilderReturning; }

        private static void ReverseCourierPath(ShipmentState shipment)
        {
            shipment.ReverseDrivingPath(true);
            shipment.DistanceTravelled=shipment.Path.Count-1-shipment.DistanceTravelled;
            shipment.RouteBlocked=true;
        }

        private static void ReturnConstructionVehicle(ShipmentState shipment)
        {
            if (shipment.Phase == ShipmentPhase.BuilderReturning) return;
            // Finish the approach into the site before turning onto the return lane.
            // Reversing the lane offset at the work position would teleport across the road.
            shipment.BuilderTurnPending=true;
            shipment.Phase = ShipmentPhase.BuilderReturning;
            shipment.PhaseProgress = 0;
            shipment.RouteBlocked = true;
        }

        private bool EnsureShipmentRoute(PlanetState planet, ShipmentState shipment, BuildingState destination)
        {
            var origin=planet.Buildings.Find(b=>b.Id==shipment.SourceId);
            var position=GroundCourierPosition(shipment);
            bool recenter=shipment.Traffic!=null && shipment.Traffic.Yielding && shipment.Traffic.YieldForId==shipment.Id;
            if(!shipment.Airborne && shipment.World!=null && HasSurfaceSite(origin,destination) &&
                (recenter || shipment.Course==null || !shipment.Path[shipment.Path.Count-1].Equals(new GridCell(destination.X,destination.Y))))
            {
                if(shipment.FailedTopology!=CargoTopology(planet).Topology &&
                    ResumeGroundTrip(planet,shipment,destination,position,IsConstructionVehicle(shipment) && destination.Id==shipment.TargetId))
                {shipment.BlockedSince=null;shipment.ReturnAttemptTopology=null;return true;}
                HandleBlockedTrip(planet,shipment,destination);return false;
            }
            if(shipment.FailedTopology.HasValue && shipment.FailedTopology==CargoTopology(planet).Topology)
            {HandleBlockedTrip(planet,shipment,destination);return false;}
            if(TryShipmentRoute(planet,shipment,destination))
            {shipment.BlockedSince=null;shipment.ReturnAttemptTopology=null;shipment.FailedTopology=null;return true;}
            if(shipment.RouteBlocked)HandleBlockedTrip(planet,shipment,destination);
            return false;
        }

        // The atlas supplies a connected corridor; the physical course starts at the
        // live position, including when a legacy vehicle is halfway through a turn.
        private static bool ResumeGroundTrip(PlanetState p,ShipmentState trip,BuildingState destination,SimPoint actual,bool work,List<GroundAgent> traffic=null)
        {
            if(destination==null || destination.Destroyed)return false;
            var at=CourierCourse.Normal(p,actual);var cell=SurfaceSite.Cell(p,at);
            int from=cell.Y*p.Width+cell.X,to=destination.Y*p.Width+destination.X;
            var map=CargoTopology(p);
            var path=SurfaceRoutes.For(p).Find(from,to,i=>i==to,(i,n,d)=>{
                int next=n.Y*p.Width+n.X;
                return (!PlanetEnvironment.BlocksGround(p.Terrain[next]) || map.Passage[next]!=0) &&
                    (map.Passage[i]==0 && map.Passage[next]==0 || GateEdgeOpen(p,new GridCell(i%p.Width,i/p.Width),n));
            });
            if(path==null)return false;
            if(path.Count==1){path.Add(PlanetGrid.Neighbor(p,cell.X,cell.Y,0));path.Add(cell);}
            BuildingState origin=null;
            foreach(var obstacle in map.Obstacles)
                if(obstacle.shape.Blocks(at,at,GroundCourierRadius(trip))){origin=obstacle.building;break;}
            CourierCourse course=null;
            if(origin==destination && traffic==null)
            {
                var dock=SurfaceSite.DockPoint(p,destination,work);
                if(CourierLegClear(p,map,actual,dock,null,destination))
                    course=new CourierCourse{Points=new[]{actual,dock},CheckedTopology=map.Topology,EdgeBerths=true};
            }
            if(course==null)course=PlanCourierCourse(p,path,origin,destination,IsConstructionVehicle(trip) && origin?.Id==trip.TargetId,work,actual,false,traffic);
            if(course==null)return false;
            // Replanning a return trip at a loading berth does not release the vehicle
            // into traffic. MoveShipment undocks it only after its first clear movement.
            bool docked=trip.Traffic?.Docked==true;
            trip.Path=path;trip.SampledPath=path;trip.SampledStart=cell;trip.Course=course;trip.Lane=null;
            trip.DrivingSampleTick=-1;trip.YieldingToCourier=0;
            trip.DistanceTravelled=0;trip.RoadEntryCentered=true;trip.PassingOffset=0;
            trip.Traffic=new GroundTrafficState{Docked=docked};trip.RouteBlocked=false;trip.FailedTopology=null;
            return true;
        }

        private void HandleBlockedTrip(PlanetState p,ShipmentState trip,BuildingState destination)
        {
            var topology=CargoTopology(p).Topology;
            if(!trip.BlockedSince.HasValue)
            {
                trip.BlockedSince=State.Tick;
                Emit(p.OwnerId,p.Id,destination.Id,"DeliveryBlocked","Zufahrt unterbrochen.");
            }
            trip.RouteBlocked=true;trip.FailedTopology=topology;
            // Allow one second for a transient closure. Retry an enclosed vehicle when the layout changes.
            if(State.Tick-trip.BlockedSince.Value<20 || trip.Airborne)return;
            if(trip.ReturnAttemptTopology==topology && (State.Tick-trip.BlockedSince.Value)%100!=0)return;
            trip.ReturnAttemptTopology=topology;
            var source=p.Buildings.Find(b=>b.Id==trip.SourceId);
            var target=p.Buildings.Find(b=>b.Id==trip.TargetId);
            var home=p.Buildings.Find(b=>b.Id==(trip.HomeId==0?source.Id:trip.HomeId));
            var actual=GroundCourierPosition(trip);
            bool loaded=trip.Amount>0 && trip.Phase!=ShipmentPhase.Loading;
            bool available(BuildingState b)
            {
                if(b==null || b.Destroyed || b.Deconstructing || !b.Built || !IsStorage(b) || BuildingOwner(p,b)!=BuildingOwner(p,source))return false;
                if(!loaded)return true;
                bool booked=b==source && (trip.RecoveryReserved || trip.Phase==ShipmentPhase.InTransit || trip.Phase==ShipmentPhase.Unloading) ||
                    b==target && trip.Phase!=ShipmentPhase.Recovering;
                return booked || FreeSpace(b)>=trip.Amount;
            }
            var depot=available(home) && ResumeGroundTrip(p,trip,home,actual,false)?home:
                p.Buildings.Find(b=>b!=home && available(b) && ResumeGroundTrip(p,trip,b,actual,false));
            if(depot==null)return;
            int resource=(int)trip.Resource;
            if(trip.HomeId!=depot.Id && trip.CourierId!=0)
            {
                OpenGarage(depot);home?.Couriers?.Remove(trip.CourierId);depot.Couriers.Add(trip.CourierId);
            }
            trip.HomeId=depot.Id;
            if(IsConstructionVehicle(trip))
            {
                trip.BuilderTurnPending=false;trip.Phase=ShipmentPhase.BuilderReturning;
            }
            else
            {
                if(trip.Phase==ShipmentPhase.Loading)source.ReservedOutgoing[resource]-=trip.Amount;
                if(trip.Phase!=ShipmentPhase.Recovering && trip.Phase!=ShipmentPhase.Returning)target.ReservedIncoming[resource]-=trip.Amount;
                if(trip.Phase==ShipmentPhase.InTransit || trip.Phase==ShipmentPhase.Unloading)source.ReservedReturnSpace-=trip.Amount;
                if(trip.RecoveryReserved)source.ReservedIncoming[resource]-=trip.Amount;
                trip.ApproachingSource=false;trip.RecoveryReserved=loaded;
                if(loaded)
                {
                    if(target==depot)trip.TargetId=source.Id;
                    trip.SourceId=depot.Id;depot.ReservedIncoming[resource]+=trip.Amount;
                    trip.Phase=ShipmentPhase.Recovering;
                }
                else {trip.Amount=0;trip.Phase=ShipmentPhase.Returning;}
            }
            trip.PhaseProgress=0;trip.BlockedSince=null;trip.ReturnAttemptTopology=null;
            Emit(p.OwnerId,p.Id,destination.Id,"CourierRecalled","Fahrzeug kehrt zur Garage zurück.");
        }

        private bool TryShipmentRoute(PlanetState planet, ShipmentState shipment, BuildingState destination)
        {
            bool routeValid = true;
            var last = shipment.Path[shipment.Path.Count - 1];
            if (last.X != destination.X || last.Y != destination.Y) routeValid = false;
            var actual=GroundCourierPosition(shipment);
            if(routeValid && shipment.Course!=null)
            {
                var map=CargoTopology(planet);
                if(shipment.Course.CheckedTopology!=map.Topology)
                {
                    // A stored or edited world may have a new obstruction. Validate the remaining
                    // physical route and, when needed, continue from the vehicle's actual location.
                    var origin=CourierEndpoint(planet,shipment,true);
                    var course=shipment.Course;
                    bool clear=true;var prev=actual;
                    int first=course.NextVertex(planet,shipment.DistanceTravelled/(shipment.Path.Count-1));
                    for(int i=first;i<course.Points.Length && clear;i++)
                    {
                        var to=course.Points[i];
                        clear=CourierLegClear(planet,map,prev,to,origin,destination);prev=to;
                    }
                    if(!clear)
                    {
                        var cell=SurfaceSite.Cell(planet,CourierCourse.Normal(planet,actual));
                        var newPath=FindPath(planet,new BuildingState{X=cell.X,Y=cell.Y},destination);
                        if(newPath==null || newPath.Count<2)newPath=shipment.Path;
                        var replacementCourse=PlanCourierCourse(planet,newPath,null,destination,false,
                            IsConstructionVehicle(shipment) && destination.Id==shipment.TargetId,actual);
                        if(replacementCourse==null)
                        {
                            if(!shipment.RouteBlocked)Emit(planet.OwnerId,planet.Id,shipment.Id,"DeliveryBlocked","Lieferweg unterbrochen. Das Fahrzeug wartet auf eine befahrbare Verbindung.");
                            shipment.RouteBlocked=true;return false;
                        }
                        shipment.Path=newPath;shipment.SampledPath=newPath;shipment.SampledStart=newPath[0];
                        shipment.DrivingSampleTick=-1;shipment.YieldingToCourier=0;
                        shipment.Lane=null;shipment.Course=replacementCourse;shipment.DistanceTravelled=0;shipment.RoadEntryCentered=true;
                    }
                    shipment.Course.CheckedTopology=map.Topology;
                }
                if(shipment.RouteBlocked)Emit(planet.OwnerId,planet.Id,shipment.Id,"DeliveryResumed","Lieferweg wieder verfügbar.");
                shipment.RouteBlocked=false;return shipment.Traffic==null || !shipment.Traffic.Yielding;
            }
            int currentIndex = Math.Min((int)shipment.DistanceTravelled, shipment.Path.Count - 1);
            for (int i = currentIndex + 1; i < shipment.Path.Count; i++)
                if (!PlanetEnvironment.Airborne(planet) && (!GateEdgeOpen(planet,shipment.Path[i-1],shipment.Path[i]) || i<shipment.Path.Count-1 && !CargoCellOpen(planet,shipment.Path[i].X,shipment.Path[i].Y))) routeValid = false;
            if(routeValid && !shipment.Airborne && currentIndex+1<shipment.Path.Count)
            {
                var current=GroundCourierPosition(shipment);
                double ahead=Math.Min(shipment.Path.Count-1,shipment.DistanceTravelled+Definitions.CourierSpeed*Definitions.TickSeconds);
                var goal=CourierPositionAt(shipment,ahead);
                var a=HexGrid.FromWorld(current.X,current.Y);var b=HexGrid.FromWorld(goal.X,goal.Y);
                routeValid=a.Equals(b) || GateEdgeOpen(planet,a,b) && (CargoCellOpen(planet,b.X,b.Y) ||
                    b.Equals(shipment.Path[0]) || b.Equals(last));
            }
            if (!routeValid)
            {
                // Curved movement also depends on the next/previous segment. Preserve the exact world
                // position and physically rejoin a reachable cell before using the replacement curve.
                var originalPosition=GroundCourierPosition(shipment);
                bool insideDepot=GroundCourierDocked(shipment);
                double fraction = shipment.DistanceTravelled - currentIndex;
                var a = shipment.Path[currentIndex];
                var b = shipment.Path[Math.Min(currentIndex + 1, shipment.Path.Count - 1)];
                List<GridCell> replacement;
                GridCell anchor=a;
                var physical=HexGrid.FromWorld(originalPosition.X,originalPosition.Y);
                if(!insideDepot && !physical.Equals(a) && !physical.Equals(b) && Inside(planet,physical.X,physical.Y))
                {
                    anchor=physical;
                    replacement=FindPath(planet,new BuildingState{X=physical.X,Y=physical.Y},destination);
                }
                else if (fraction < 0.000000001 || IsConstructionVehicle(shipment)&&shipment.Phase!=ShipmentPhase.BuilderReturning&&b.X==destination.X&&b.Y==destination.Y)
                {
                    replacement = FindPath(planet, new BuildingState { X = a.X, Y = a.Y }, destination);
                }
                else
                {
                    replacement = CargoCellOpen(planet,b.X,b.Y)?FindPath(planet, new BuildingState { X = b.X, Y = b.Y }, destination):null;
                    if (replacement != null) anchor=b;
                    else
                    {
                        replacement = FindPath(planet, new BuildingState { X = a.X, Y = a.Y }, destination);
                    }
                }
                if (replacement == null)
                {
                    if (!shipment.RouteBlocked)
                        Emit(planet.OwnerId, planet.Id, shipment.Id, "DeliveryBlocked", IsConstructionVehicle(shipment) ?
                            "Baufahrzeug wartet auf eine befahrbare Verbindung." : "Lieferweg unterbrochen. Ladung bleibt im Transporter.");
                    shipment.RouteBlocked = true;
                    return false;
                }
                shipment.Path = replacement; shipment.DistanceTravelled = 0;
                shipment.PassingOffset=0;shipment.RoadEntryCentered=!insideDepot;
                var anchorPosition=HexGrid.ToWorld(anchor.X,anchor.Y);
                if(!insideDepot&&Distance(originalPosition.X,originalPosition.Y,anchorPosition.X,anchorPosition.Y)>GroundTrafficTolerance)
                {
                    if(shipment.Traffic==null)shipment.Traffic=new GroundTrafficState();
                    shipment.Traffic.Yielding=true;shipment.Traffic.Docked=false;shipment.Traffic.YieldForId=shipment.Id;
                    shipment.Traffic.YieldSinceTick=State.Tick;shipment.Traffic.StartX=originalPosition.X;shipment.Traffic.StartY=originalPosition.Y;
                    shipment.Traffic.GoalX=anchor.X;shipment.Traffic.GoalY=anchor.Y;shipment.Traffic.Progress=0;
                    if(shipment.Phase==ShipmentPhase.Building)shipment.Phase=ShipmentPhase.BuilderOutbound;
                }
            }
            if (shipment.RouteBlocked)
                Emit(planet.OwnerId, planet.Id, shipment.Id, "DeliveryResumed", "Lieferweg wieder verfügbar.");
            shipment.RouteBlocked = false;
            return shipment.Traffic==null||!shipment.Traffic.Yielding;
        }
    }
}
