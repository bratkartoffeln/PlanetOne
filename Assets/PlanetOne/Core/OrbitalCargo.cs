using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace PlanetOne.Core
{
    public enum RocketMission { Yard, Export, Import, Supplies, Jump, ReturnToPad, ReturnToShip }

    [DataContract, Serializable]
    public sealed class CargoRocket
    {
        [DataMember] public long PortId;
        [DataMember] public int PlanetId, PortOwner, Ticks, Duration;
        [DataMember] public RocketMission Mission;
        [DataMember] public int[] Manifest;
        [DataMember] public bool Loaded;
        [DataMember] public long QueueOrder;
        public bool Waiting => QueueOrder > 0;
        [DataMember(EmitDefaultValue=false)] public FreightJob LandingReceipt;
        public bool Descending => Mission == RocketMission.Import || Mission == RocketMission.ReturnToPad;
        public bool Returning => Mission == RocketMission.ReturnToPad || Mission == RocketMission.ReturnToShip;
        // The pad and the ground launch retain their own service time. Only the orbital
        // flight advances at the fleet's cruise rate (ten simulation ticks per interval).
        [DataMember(EmitDefaultValue=false)] public int OrbitalSubtick;
        private int IntervalAt(int tick)
        {
            double phase=(tick+.5)/Duration;
            if(Descending)phase=1-phase;
            return phase>=.38 && phase<.8 ? (int)Math.Round(1/Definitions.SpaceUnitScale) : 1;
        }
        internal int IntervalTicks => IntervalAt(Ticks);
        public double Progress => (Ticks+(double)OrbitalSubtick/IntervalTicks)/Duration;
        public double RenderProgress(double interpolation) => Math.Max(0,Progress-(1-interpolation)/(IntervalAt(OrbitalSubtick==0?Ticks-1:Ticks)*Duration));
    }

    public sealed partial class ShipState
    {
        [DataMember(EmitDefaultValue=false)] public CargoRocket Rocket;
    }

    public sealed partial class GameSimulation
    {
        public const int YardRocketCapacity = 24;
        private bool PadBusy(BuildingState port)
        {
            return State.Ships.Exists(s => s.Rocket != null && s.Rocket.PortId == port.Id);
        }

        private void StartRocket(ShipState ship, BuildingState port, RocketMission mission, int[] manifest)
        {
            // Freight contracts already reserve their source and destination when accepted.
            if (mission != RocketMission.Export && mission != RocketMission.Import)
                for (int r = 0; r < manifest.Length; r++) port.ReservedOutgoing[r] += manifest[r];
            long queueOrder=0;
            foreach(var other in State.Ships)
                if(other.Rocket!=null && other.Rocket.PortId==port.Id)queueOrder=Math.Max(queueOrder,other.Rocket.QueueOrder+1);
            ship.Rocket = new CargoRocket { PortId=port.Id, PlanetId=port.PlanetId, Mission=mission, Manifest=manifest,
                PortOwner=BuildingOwner(FindPlanet(port.PlanetId),port), QueueOrder=queueOrder,
                Duration=(int)Math.Ceiling(Math.Max(4.5,Total(manifest)*Definitions.SpaceTransferSeconds)/Definitions.TickSeconds) };
        }

        private static int[] RocketManifest(int resource, int amount)
        {
            var manifest = new int[Definitions.ResourceCount];
            manifest[resource] = amount;
            return manifest;
        }

        private void SupplyYard(ShipState yard, BuildingState port)
        {
            if (yard.Rocket != null || PadBusy(port)) return;
            var manifest = new int[Definitions.ResourceCount];
            int needed=0;
            bool refitting=State.Ships.Exists(s=>!s.Destroyed && !s.Consumed && s.Order==ShipOrder.ShieldRefit && s.CombatTargetId==yard.Id);
            int space = Math.Min(YardRocketCapacity, Definitions.Ships[(int)yard.Kind].Capacity - Total(yard.Cargo));
            for (int r = 0; r < manifest.Length && space > 0; r++)
            {
                int wanted = yard.ProductionKind >= 0 && !yard.ProductionPaid ? Definitions.Ships[yard.ProductionKind].Cost[r] : 0;
                if (r == (int)ResourceKind.Parts) wanted = Math.Max(wanted,8);
                if (refitting && r==(int)ResourceKind.Electronics) wanted=Math.Max(wanted,Definitions.ShieldElectronics);
                int missing = Math.Max(0,wanted-yard.Cargo[r]);
                needed+=missing;
                manifest[r] = Math.Min(space,Math.Min(missing,port.Inventory[r]-port.ReservedOutgoing[r]));
                space -= manifest[r];
            }
            int packed=Total(manifest);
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
                if (!flight.Returning && !port.Operational && (!flight.Loaded || flight.Ticks*5>=flight.Duration*4))
                { ship.Status="Frachtumschlag pausiert: "+port.Status; continue; }
                if (flight.Waiting)
                {
                    bool ahead=State.Ships.Exists(other=>other!=ship && other.Rocket!=null && other.Rocket.PortId==flight.PortId &&
                        other.Rocket.QueueOrder<flight.QueueOrder);
                    if(ahead){ship.Status="Fracht reserviert · wartet auf freie Startrampe"; continue;}
                    flight.QueueOrder=0;
                }
                if(++flight.OrbitalSubtick<flight.IntervalTicks)continue;
                flight.OrbitalSubtick=0;
                flight.Ticks++;
                if (!flight.Loaded && flight.Ticks*5 >= flight.Duration)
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
                ship.Status = flight.Descending ? "Frachtlander zur Rampe" : "Transportrakete zum Orbitaldock";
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
                if(flight.OrbitalSubtick>0)
                {
                    flight.Ticks=flight.Duration-flight.Ticks-1;
                    flight.OrbitalSubtick=flight.IntervalTicks-flight.OrbitalSubtick;
                }
                else flight.Ticks=flight.Duration-flight.Ticks;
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
                BuildingState port;
                HashSet<long> slots;
                if(!queues.TryGetValue(rocket.PortId,out slots))queues[rocket.PortId]=slots=new HashSet<long>();
                Require(Enum.IsDefined(typeof(RocketMission),rocket.Mission) && buildings.TryGetValue(rocket.PortId,out port) &&
                    port.PlanetId==rocket.PlanetId && port.Kind==BuildingKind.Spaceport && slots.Add(rocket.QueueOrder) && rocket.QueueOrder>=0 && rocket.QueueOrder<=int.MaxValue &&
                    (!rocket.Waiting || rocket.Ticks==0 && !rocket.Loaded && (rocket.Mission==RocketMission.Jump || rocket.Mission==RocketMission.Supplies)) &&
                    state.Factions.Exists(f=>f.Id==rocket.PortOwner),"Ungültige Startrampe oder Doppelbelegung.");
                Require(amount>0 && amount<=Definitions.Ships[(int)ship.Kind].Capacity && rocket.Ticks>=0 && rocket.Ticks<rocket.Duration &&
                    rocket.Duration==(int)Math.Ceiling(Math.Max(4.5,amount*Definitions.SpaceTransferSeconds)/Definitions.TickSeconds) &&
                    rocket.OrbitalSubtick>=0 && rocket.OrbitalSubtick<rocket.IntervalTicks &&
                    (rocket.Returning ? rocket.Loaded : rocket.Loaded==(rocket.Ticks*5>=rocket.Duration)) &&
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
                    Require(aboard+amount<=Definitions.Ships[(int)ship.Kind].Capacity,"Kein Frachtraum für angekündigte Raketenladung.");
                }
                if(rocket.Mission==RocketMission.Yard)Require(ship.Kind==ShipKind.OrbitalYard && amount<=GameSimulation.YardRocketCapacity,"Ungültige Werftlieferung.");
                if(rocket.Mission==RocketMission.Supplies)Require(ship.Kind==ShipKind.LandingTransport,"Ungültige Trägerversorgung.");
                if(rocket.Mission==RocketMission.Jump)Require(state.JumpFlights!=null && ship.Kind!=ShipKind.OrbitalYard,"Sprungversorgung ohne Verbindung.");
            }
        }
    }
}
