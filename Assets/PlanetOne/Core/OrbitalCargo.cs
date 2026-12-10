using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace PlanetOne.Core
{
    public enum RocketMission { Yard, Export, Import, Supplies, Jump, ReturnToPad, ReturnToShip }

    [DataContract, Serializable]
    public sealed class CargoRocket
    {
        public const int Capacity=100;
        [DataMember] public long PortId;
        [DataMember] public int PlanetId, PortOwner, Ticks, Duration;
        [DataMember] public RocketMission Mission;
        [DataMember] public int[] Manifest;
        // A jump order may reserve another load of the same resource at the pad.
        [DataMember(EmitDefaultValue=false)] public int RemainingJumpLoad;
        [DataMember] public bool Loaded;
        [DataMember] public long QueueOrder;
        public bool Waiting => QueueOrder > 0;
        [DataMember(EmitDefaultValue=false)] public FreightJob LandingReceipt;
        public bool Descending => Mission == RocketMission.Import || Mission == RocketMission.ReturnToPad;
        public bool Returning => Mission == RocketMission.ReturnToPad || Mission == RocketMission.ReturnToShip;
        // The pad chooses the smallest carrier that fits the complete manifest.
        public static int CarrierCapacity(int amount) => amount<=32?32:amount<=64?64:Capacity;
        public int Payload { get {int total=0;foreach(int quantity in Manifest)total+=quantity;return total;} }
        internal static int CruiseTicks(int amount)
        {
            int capacity=CarrierCapacity(amount);
            double seconds=capacity==32?6:capacity==64?5.5:5;
            return (int)Math.Round(seconds*Definitions.SpaceFreightRate/Definitions.TickSeconds);
        }
        [DataMember] public int HandlingTicks;
        [DataMember(Name="OrbitalSubtick",EmitDefaultValue=false)] private int legacySubtick;
        internal static int HandlingTime(int amount) =>
            (int)Math.Ceiling(Math.Max(4.5,amount*Definitions.SpaceTransferSeconds)*.2/Definitions.TickSeconds);

        internal void SetLoadTime(int amount)
        {
            int handling=HandlingTime(amount);
            if(HandlingTicks>0)Ticks=(int)((long)Ticks*handling/HandlingTicks);
            HandlingTicks=handling;Duration=handling*2+CruiseTicks(amount);
        }
        public double ProgressAt(double tick)
        {
            if(tick<HandlingTicks)return .2*tick/HandlingTicks;
            if(tick<Duration-HandlingTicks)return .2+.6*(tick-HandlingTicks)/(Duration-2*HandlingTicks);
            return .8+.2*(tick-Duration+HandlingTicks)/HandlingTicks;
        }
        public double Progress => ProgressAt(Ticks);
        public double RenderTicks(double interpolation) =>
            Ticks-Math.Min(Ticks,Definitions.SpaceFreightRate)*(1-interpolation);

        [OnDeserialized]
        private void RestoreLegacyFlight(StreamingContext context)
        {
            if(HandlingTicks!=0 || Manifest==null || Duration<=0 || Ticks<0 || Ticks>=Duration)return;
            int amount=0;
            foreach(int quantity in Manifest){if(quantity<0 || quantity>Capacity)return;amount+=quantity;}
            if(amount<=0 || amount>Capacity || Duration!=(int)Math.Ceiling(Math.Max(4.5,amount*Definitions.SpaceTransferSeconds)/Definitions.TickSeconds))return;
            double phase=(Ticks+.5)/Duration;
            if(Descending)phase=1-phase;
            int oldInterval=phase>=.38 && phase<.8?10:1;
            if(legacySubtick<0 || legacySubtick>=oldInterval)return;
            double progress=(Ticks+(double)legacySubtick/oldInterval)/Duration;
            SetLoadTime(amount);
            double elapsed=progress<.2?progress*HandlingTicks/.2:
                progress<.8?HandlingTicks+(progress-.2)*CruiseTicks(amount)/.6:Duration-(1-progress)*HandlingTicks/.2;
            Ticks=Math.Min(Duration-1,(int)Math.Floor(elapsed+1e-8));legacySubtick=0;
        }
    }

    public sealed partial class ShipState
    {
        [DataMember(EmitDefaultValue=false)] public CargoRocket Rocket;
    }

    public sealed partial class GameSimulation
    {
        public static SimPoint PortDockOffset(PlanetState planet,BuildingState port)
        {
            double angle=(port.X*19+port.Y*13)*Math.PI/180;
            var radial=new SimPoint(Math.Cos(angle),Math.Sin(angle),.65);
            return radial*((NavigationBodyRadius(planet)+1.5/SystemDisplayScale)/radial.Length)+new SimPoint(0,0,.65/SystemDisplayScale);
        }

        private void RepairShipsNearPorts()
        {
            if(State.Tick%Definitions.PortRepairTicks!=0)return;
            HashSet<long> serviced=null;
            foreach(var p in State.Planets)foreach(var port in p.Buildings)
            {
                if(port.Kind!=BuildingKind.Spaceport || port.Destroyed || !port.Operational || port.Deconstructing ||
                    port.Inventory[(int)ResourceKind.Parts]<=port.ReservedOutgoing[(int)ResourceKind.Parts])continue;
                var dock=GetOrbitPosition(p.Id)+PortDockOffset(p,port);
                var owner=BuildingOwner(p,port);
                ShipState patient=null;double lowest=1;
                foreach(var ship in State.Ships)
                {
                    if(!OccupiesSpace(ship) || ship.Kind==ShipKind.OrbitalYard || ship.Order==ShipOrder.Repair ||
                        serviced?.Contains(ship.Id)==true || (ship.FlightPosition-dock).LengthSquared>Definitions.PortRepairRadius*Definitions.PortRepairRadius ||
                        !HasAccess(ship.OwnerId,owner,p.Id,AccessRight.Repair))continue;
                    double fraction=ship.Health/Definitions.SpaceWeapons[(int)ship.Kind].Health;
                    if(fraction<lowest){lowest=fraction;patient=ship;}
                }
                if(patient==null)continue;
                port.Inventory[(int)ResourceKind.Parts]--;p.ConsumedTotals[(int)ResourceKind.Parts]++;
                patient.Health=Math.Min(Definitions.SpaceWeapons[(int)patient.Kind].Health,patient.Health+Definitions.PortRepairPoints);
                if(serviced==null)serviced=new HashSet<long>();serviced.Add(patient.Id);
            }
        }
        private bool PadBusy(BuildingState port)
        {
            return State.Ships.Exists(s => s.Rocket != null && s.Rocket.PortId == port.Id);
        }

        private void StartRocket(ShipState ship, BuildingState port, RocketMission mission, int[] manifest)
        {
            int amount=Total(manifest);
            if(amount<=0 || amount>CargoRocket.Capacity)throw new ArgumentOutOfRangeException(nameof(manifest));
            // Freight contracts already reserve their source and destination when accepted.
            if (mission != RocketMission.Export && mission != RocketMission.Import)
                for (int r = 0; r < manifest.Length; r++) port.ReservedOutgoing[r] += manifest[r];
            long queueOrder=0;
            foreach(var other in State.Ships)
                if(other.Rocket!=null && other.Rocket.PortId==port.Id)queueOrder=Math.Max(queueOrder,other.Rocket.QueueOrder+1);
            ship.Rocket = new CargoRocket { PortId=port.Id, PlanetId=port.PlanetId, Mission=mission, Manifest=manifest,
                PortOwner=BuildingOwner(FindPlanet(port.PlanetId),port), QueueOrder=queueOrder };
            ship.Rocket.SetLoadTime(amount);
        }

        private static int[] RocketManifest(int resource, int amount)
        {
            var manifest = new int[Definitions.ResourceCount];
            manifest[resource] = amount;
            return manifest;
        }

        private int[] YardStock(ShipState yard)
        {
            var wanted=ShipBuildStock(yard.ProductionKind,yard.ProductionPaid,yard.ShipQueue,Definitions.Ships[(int)yard.Kind].Capacity);
            int parts=(int)ResourceKind.Parts,electronics=(int)ResourceKind.Electronics;
            wanted[parts]=Math.Max(wanted[parts],8);
            if(State.Ships.Exists(s=>!s.Destroyed && !s.Consumed && s.Order==ShipOrder.ShieldRefit && s.CombatTargetId==yard.Id))
                wanted[electronics]=Math.Max(wanted[electronics],Definitions.ShieldElectronics);
            return wanted;
        }

        private void SupplyYard(ShipState yard, BuildingState port)
        {
            var loading=yard.Rocket;
            if(loading==null ? PadBusy(port) : loading.PortId!=port.Id || loading.Loaded ||
                loading.Mission!=RocketMission.Yard || yard.ShipQueue==null || yard.ShipQueue.Count==0)return;
            int packedBefore=loading==null?0:Total(loading.Manifest);
            if(packedBefore>=CargoRocket.Capacity)return;
            var manifest=loading==null?new int[Definitions.ResourceCount]:(int[])loading.Manifest.Clone();
            int needed=0;
            var wanted=YardStock(yard);
            int space = Math.Min(CargoRocket.Capacity, Definitions.Ships[(int)yard.Kind].Capacity - Total(yard.Cargo))-packedBefore;
            var cumulative=new int[Definitions.ResourceCount];
            void Pack(int[] demand)
            {
                for(int r=0;r<manifest.Length && space>0;r++)
                {
                    int missing=Math.Min(demand[r],wanted[r])-yard.Cargo[r]-manifest[r];
                    int available=port.Inventory[r]-port.ReservedOutgoing[r]-manifest[r]+(loading==null?0:loading.Manifest[r]);
                    int add=Math.Max(0,Math.Min(space,Math.Min(missing,available)));
                    manifest[r]+=add;space-=add;
                }
            }
            void PackShip(int kind)
            {
                var cost=Definitions.Ships[kind].Cost;
                for(int r=0;r<cost.Length;r++)cumulative[r]+=cost[r];
                Pack(cumulative);
            }
            if(yard.ProductionKind>=0 && !yard.ProductionPaid)PackShip(yard.ProductionKind);
            if(yard.ShipQueue!=null)
                for(int i=0;i<Math.Min(Definitions.ProductionLookahead,yard.ShipQueue.Count) && space>0;i++)
                    PackShip((int)yard.ShipQueue[i]);
            Pack(wanted);
            for(int r=0;r<wanted.Length;r++)needed+=Math.Max(0,wanted[r]-yard.Cargo[r]);
            int packed=Total(manifest);
            if(loading!=null)
            {
                if(packed==packedBefore)return;
                for(int r=0;r<manifest.Length;r++)port.ReservedOutgoing[r]+=manifest[r]-loading.Manifest[r];
                loading.SetLoadTime(packed);loading.Manifest=manifest;
                return;
            }
            if(packed==0){yard.ActionProgress=0;return;}
            yard.ActionProgress+=Definitions.TickSeconds;
            if(space>0 && packed<needed && yard.ActionProgress<3) return;
            yard.ActionProgress=0;
            StartRocket(yard,port,RocketMission.Yard,manifest);
        }

        private void TickCargoRockets()
        {
            // A loaded jump removes the receiving ship from this system at handover.
            for (int i = State.Ships.Count-1; i >= 0; i--)
            {
                var ship = State.Ships[i];
                var flight = ship.Rocket;
                if (flight == null) continue;
                var port = FindBuilding(flight.PortId);
                if (!flight.Returning && ship.Freight != null && ship.Freight.TreatyId != 0 &&
                    !TradePortValid(ship.Freight,port,flight.Mission == RocketMission.Export))
                { CancelFreight(ship); continue; }
                if (!flight.Returning && (!PortOwned(port,flight.PortOwner) || ship.Destroyed || ship.Consumed))
                { CancelFreight(ship); continue; }
                if (!flight.Returning && !port.Operational && (!flight.Loaded || flight.Ticks>=flight.Duration-flight.HandlingTicks))
                { ship.Status="Frachtumschlag pausiert: "+port.Status; continue; }
                if (flight.Waiting)
                {
                    bool ahead=State.Ships.Exists(other=>other!=ship && other.Rocket!=null && other.Rocket.PortId==flight.PortId &&
                        other.Rocket.QueueOrder<flight.QueueOrder);
                    if(ahead){ship.Status="Fracht reserviert · wartet auf freie Startrampe"; continue;}
                    flight.QueueOrder=0;
                }
                flight.Ticks++;
                if (!flight.Loaded && flight.Ticks>=flight.HandlingTicks)
                {
                    for (int r = 0; r < flight.Manifest.Length; r++)
                    {
                        int amount = flight.Manifest[r];
                        if (flight.Descending) ship.Cargo[r] -= amount;
                        else
                        {
                            port.Inventory[r] -= amount;
                            port.ReservedOutgoing[r] -= amount;
                            port.ReservedReturnSpace += amount;
                        }
                    }
                    flight.Loaded = true;
                }
                if (ship.Freight != null && (flight.Mission == RocketMission.Export || flight.Mission == RocketMission.Import))
                    ship.Freight.Progress = flight.Progress * ship.Freight.Amount * Definitions.SpaceTransferSeconds;
                ship.Status = flight.Descending ? "Frachtlander zur Rampe" : "Transportrakete zu Schiff #"+ship.Id;
                if (flight.Ticks < flight.Duration) continue;
                bool shipAvailable = !ship.Destroyed && !ship.Consumed;
                bool padAvailable = port != null && !port.Destroyed && BuildingOwner(FindPlanet(flight.PlanetId),port)==flight.PortOwner;
                bool toPad = flight.Descending ? padAvailable : !shipAvailable && padAvailable;
                for (int r=0; r<flight.Manifest.Length; r++)
                {
                    int amount=flight.Manifest[r];
                    if (port!=null)
                    {
                        if (flight.Mission==RocketMission.Import) port.ReservedIncoming[r]-=amount;
                        else port.ReservedReturnSpace-=amount;
                    }
                    if (toPad) port.Inventory[r]+=amount;
                    else if (shipAvailable) ship.Cargo[r]+=amount;
                    else FindPlanet(flight.PlanetId).LostTotals[r]+=amount;
                }
                ship.Rocket=null;
                if (toPad && flight.LandingReceipt!=null && TradePortValid(flight.LandingReceipt,port,false)) CreditTrade(flight.LandingReceipt);
                if (flight.Mission==RocketMission.Export)
                {
                    ship.Freight.Phase=FreightPhase.Deliver; ship.Freight.Progress=0; ResetSpaceDestination(ship);
                }
                else if (flight.Mission==RocketMission.Import)
                {
                    if(ship.Freight.TreatyId!=0) CreditTrade(ship.Freight);
                    ship.Freight=null; ship.TargetPlanetId=flight.PlanetId; ship.Order=ShipOrder.Guard;
                    ship.Status="Fracht an der Startrampe entladen";
                }
                else if (flight.Mission==RocketMission.Jump)
                {
                    if(flight.RemainingJumpLoad>0)
                    {
                        int resource=Array.FindIndex(flight.Manifest,n=>n>0);
                        port.ReservedOutgoing[resource]-=flight.RemainingJumpLoad;
                        StartJumpRocket(ship,port,resource,flight.RemainingJumpLoad);
                        continue;
                    }
                    string error=JumpError(ship.OwnerId,ship.Id,0,0);
                    if(error==null) DepartJump(ship); else ship.Status=error;
                }
            }
        }

        // A launched consignment stays in the rocket. It flies back before its source can use the goods again.
        private void AbortRocket(ShipState ship, bool carrierLost)
        {
            var flight=ship.Rocket;
            if (flight==null || flight.Returning) return;
            var port=FindBuilding(flight.PortId);
            if(flight.RemainingJumpLoad>0)
            {
                if(port!=null)port.ReservedOutgoing[Array.FindIndex(flight.Manifest,n=>n>0)]-=flight.RemainingJumpLoad;
                flight.RemainingJumpLoad=0;
            }
            if (!flight.Loaded)
            {
                if (flight.Mission!=RocketMission.Export && flight.Mission!=RocketMission.Import && port!=null)
                    for(int r=0;r<flight.Manifest.Length;r++)port.ReservedOutgoing[r]-=flight.Manifest[r];
                ship.Rocket=null;
                return;
            }
            if (flight.Mission==RocketMission.Import && port!=null)
                port.ReservedReturnSpace+=Total(flight.Manifest);
            if (flight.Mission==RocketMission.Import && carrierLost)
            {
                // Goods already en route survive the loss of their carrier.
                if (ship.Freight.TreatyId>0) flight.LandingReceipt=ship.Freight;
                flight.Mission=RocketMission.ReturnToPad;
            }
            else
            {
                flight.Mission=flight.Descending ? RocketMission.ReturnToShip : RocketMission.ReturnToPad;
                flight.Ticks=flight.Duration-flight.Ticks;
            }
        }
    }

    public static partial class SaveCodec
    {
        private static void ValidateCargoRockets(GameState state, Dictionary<long,BuildingState> buildings)
        {
            var queues=new Dictionary<long,HashSet<long>>();
            foreach(var ship in state.Ships)
            {
                var rocket=ship.Rocket;
                if(rocket==null) continue;
                Goods(rocket.Manifest);
                int amount=0;
                foreach(int value in rocket.Manifest)amount+=value;
                Require(amount>0 && amount<=CargoRocket.Capacity && Array.TrueForAll(rocket.Manifest,n=>n<=CargoRocket.Capacity) &&
                    rocket.RemainingJumpLoad>=0 && rocket.RemainingJumpLoad<=Definitions.Ships[(int)ship.Kind].Capacity-amount &&
                    (rocket.RemainingJumpLoad==0 || rocket.Mission==RocketMission.Jump && amount==CargoRocket.Capacity &&
                     Array.Exists(rocket.Manifest,n=>n==amount)),"Ungültige Raketenfracht oder Sprungreservierung.");
                BuildingState port;
                HashSet<long> slots;
                if(!queues.TryGetValue(rocket.PortId,out slots))queues[rocket.PortId]=slots=new HashSet<long>();
                Require(Enum.IsDefined(typeof(RocketMission),rocket.Mission) && buildings.TryGetValue(rocket.PortId,out port) &&
                    port.PlanetId==rocket.PlanetId && port.Kind==BuildingKind.Spaceport && slots.Add(rocket.QueueOrder) && rocket.QueueOrder>=0 && rocket.QueueOrder<=int.MaxValue &&
                    (!rocket.Waiting || rocket.Ticks==0 && !rocket.Loaded && (rocket.Mission==RocketMission.Jump || rocket.Mission==RocketMission.Supplies)) &&
                    state.Factions.Exists(f=>f.Id==rocket.PortOwner),"Ungültige Startrampe oder Doppelbelegung.");
                Require(amount>0 && amount<=Definitions.Ships[(int)ship.Kind].Capacity && rocket.Ticks>=0 && rocket.Ticks<rocket.Duration &&
                    rocket.HandlingTicks==CargoRocket.HandlingTime(amount) && rocket.Duration==rocket.HandlingTicks*2+CargoRocket.CruiseTicks(amount) &&
                    (rocket.Returning ? rocket.Loaded : rocket.Loaded==(rocket.Ticks>=rocket.HandlingTicks)) &&
                    (rocket.Returning || !ship.Destroyed && !ship.Consumed),"Ungültige Raketenladung oder Flugphase.");
                if(rocket.Mission==RocketMission.Export || rocket.Mission==RocketMission.Import)
                {
                    var job=ship.Freight;
                    bool up=rocket.Mission==RocketMission.Export;
                    Require(job!=null && job.WreckId==0 && job.Phase==(up ? FreightPhase.Loading : FreightPhase.Unloading) &&
                        rocket.PortId==(up ? job.SourceId : job.TargetId) && job.Amount==amount &&
                        rocket.Manifest[(int)job.Resource]==amount,"Rakete und Frachtauftrag widersprechen sich.");
                }
                else Require(ship.Freight==null,"Rakete ist doppelt beauftragt.");
                var receipt=rocket.LandingReceipt;
                if(receipt!=null)Require(rocket.Mission==RocketMission.ReturnToPad && rocket.Loaded && ship.Destroyed &&
                    receipt.TargetId==rocket.PortId && receipt.Amount==amount && Enum.IsDefined(typeof(ResourceKind),receipt.Resource) &&
                    rocket.Manifest[(int)receipt.Resource]==amount && state.Treaties.Exists(t=>t.Id==receipt.TreatyId && t.Terms.Kind==TreatyKind.Trade),
                    "Ungültiger Handelsbeleg im Frachtlander.");
                if(!rocket.Descending && !ship.Destroyed)
                {
                    int aboard=0;foreach(int value in ship.Cargo)aboard+=value;
                    Require(aboard+amount+rocket.RemainingJumpLoad<=Definitions.Ships[(int)ship.Kind].Capacity,"Kein Frachtraum für angekündigte Raketenladung.");
                }
                if(rocket.Mission==RocketMission.Yard)Require(ship.Kind==ShipKind.OrbitalYard,"Ungültige Werftlieferung.");
                if(rocket.Mission==RocketMission.Supplies)Require(ship.Kind==ShipKind.LandingTransport,"Ungültige Trägerversorgung.");
                if(rocket.Mission==RocketMission.Jump)Require(state.JumpFlights!=null && ship.Kind!=ShipKind.OrbitalYard,"Sprungversorgung ohne Verbindung.");
            }
        }
    }
}
