using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private readonly Dictionary<long, Transform> wreckViews = new Dictionary<long, Transform>();
        private long selectedWreckId;

        private void UpdateWreckViews()
        {
            foreach (var wreck in simulation.State.Ships)
            {
                if (!wreck.Destroyed) continue;
                Transform view;
                wreckViews.TryGetValue(wreck.Id, out view);
                if (!simulation.IsWreckVisible(PlayerFactionId, wreck))
                {
                    if (view != null) view.gameObject.SetActive(false);
                    continue;
                }
                if (view == null)
                {
                    view = new GameObject("Frachtwrack #" + wreck.Id).transform;
                    view.SetParent(spaceRoot, false);
                    view.localScale=Vector3.one*(float)Definitions.SpaceUnitScale;
                    view.position = SpacePosition(wreck.FlightPosition);
                    for (int i = 0; i < 3; i++)
                    {
                        var crate = Part(view, "Treibcontainer", new Vector3((i-1)*.23f,i*.06f,i%2*.25f),
                            new Vector3(.20f,.14f,.29f), Industrial);
                        crate.localRotation = Quaternion.Euler(i*21, i*37, i*12);
                    }
                    Rod(view,"Rumpfstrebe",new Vector3(-.26f,-.08f,-.25f),new Vector3(.32f,.11f,.15f),.055f,Steel);
                    wreckViews[wreck.Id] = view;
                }
                view.gameObject.SetActive(true);
            }
        }

        private void DrawWreckMarkers(float scale)
        {
            foreach (var item in wreckViews)
            {
                if (!item.Value.gameObject.activeSelf) continue;
                var p = sceneCamera.WorldToScreenPoint(item.Value.position);
                if (p.z <= 0 || !sceneCamera.pixelRect.Contains(p)) continue;
                var rect = new Rect(p.x/scale-9, (Screen.height-p.y)/scale-9,18,18);
                DrawTargetBrackets(rect, Amber);
                if (item.Key == selectedWreckId)
                    GUI.Label(new Rect(rect.xMax+3,rect.y-1,110,24),"Wrack #"+item.Key,smallStyle);
            }
        }

        internal bool FocusWreck(long id)
        {
            var wreck = simulation.State.Ships.Find(s => s.Id == id);
            if (wreck == null || !simulation.IsWreckVisible(PlayerFactionId, wreck)) return false;
            selectedWreckId = id;
            spaceZoom = 7;
            SetSpaceFocus(SpacePosition(wreck.FlightPosition));
            return true;
        }

        private bool PickWreck(Vector2 point)
        {
            long id = 0;
            float best = 14 * UiScale;
            foreach (var item in wreckViews)
            {
                if (!item.Value.gameObject.activeSelf) continue;
                var p = sceneCamera.WorldToScreenPoint(item.Value.position);
                float distance = Vector2.Distance(point, p);
                if (p.z > 0 && distance < best) { id = item.Key; best = distance; }
            }
            if (id == 0) return false;
            selectedWreckId = id;
            OpenSalvagePanel();
            return true;
        }

        private void OpenSalvagePanel()
        {
            jumpPanelOpen = false;
            SetSpaceWorkspace(0,4);
        }

        private void DrawSalvagePanel()
        {
            WorkspaceHeading("Bergung","Schiff und Wrack auswählen. Ein Klick auf eine Ware beauftragt Bergung und Rückflug.");
            ShipState selected = null;
            bool hasSalvager = false;
            foreach (var ship in simulation.State.Ships)
            {
                if (ship.Destroyed || ship.Consumed || ship.OwnerId != PlayerFactionId || ship.Kind != ShipKind.Salvager) continue;
                hasSalvager = true;
                if (WorkspaceButton("Bergungsschiff #"+ship.Id, selectedShips.Contains(ship.Id))) SelectShip(ship.Id);
                if (selectedShips.Contains(ship.Id) && selected == null) selected = ship;
            }
            if (!hasSalvager && WorkspaceButton("Bergungsschiff in der Orbitalwerft bauen")) OpenShipbuilding(true,0);
            if (selected != null)
            {
                GUILayout.Label(selected.Status,smallStyle);
                if (selected.Freight != null && WorkspaceButton("Auftrag abbrechen")) RequestSpaceOrder(CommandKind.CancelFreight,selected.Id);
            }
            DrawWreckSelection(out var wreck, out var contact);
            if (contact == null) return;
            if (WorkspaceButton("Wrack ansehen")) FocusWreck(wreck.Id);
            var port = ChoosePort(true);
            if (port == null) return;
            int portSpace = GameSimulation.FreeSpace(port);
            if (portSpace == 0) GUILayout.Label("Der Zielhafen hat keinen freien Lagerplatz.",smallStyle);
            bool enabled = GUI.enabled;
            for (int r = 0; r < contact.Available.Length; r++)
            {
                if (wreck.WreckCargo[r] <= 0) continue;
                int capacity = Definitions.Ships[(int)ShipKind.Salvager].Capacity;
                int amount = Mathf.Min(Mathf.Min(capacity, portSpace),contact.Available[r]);
                GUI.enabled = enabled && selected != null && selected.Freight == null && amount > 0;
                if (WorkspaceButton(amount+" "+Definitions.ResourceName((ResourceKind)r)+" bergen · "+contact.Available[r]+" frei"))
                    RequestSpaceOrder(CommandKind.SalvageCargo,selected.Id,wreck.Id,port.PlanetId,r,capacity,destination:port.Id);
            }
            GUI.enabled = enabled;
        }

        private void DrawWreckSelection(out ShipState selected, out WreckContact contact)
        {
            selected = null;
            contact = null;
            foreach (var wreck in simulation.State.Ships)
            {
                var observation = simulation.GetWreckContact(PlayerFactionId, wreck);
                if (observation == null) continue;
                if (WorkspaceButton("Wrack #"+wreck.Id+" · "+GoodsText(wreck.WreckCargo), selectedWreckId == wreck.Id))
                    selectedWreckId = wreck.Id;
                if (selected == null || selectedWreckId == wreck.Id) { selected = wreck; contact = observation; }
            }
            if (selected == null) GUILayout.Label("Keine Wrackladung im Sensorbereich.",smallStyle);
            else selectedWreckId = selected.Id;
        }
    }
}
