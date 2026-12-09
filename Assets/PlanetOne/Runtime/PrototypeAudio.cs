using System;
using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        [Serializable] private sealed class AudioSettingsData
        {
            public float Master=.8f, Effects=.8f, Music=.28f;
            public bool Muted;
            public void Normalize()
            {
                Master=Level(Master,.8f); Effects=Level(Effects,.8f); Music=Level(Music,.28f);
            }
            private static float Level(float value,float fallback)
            {return float.IsNaN(value)||float.IsInfinity(value)?fallback:Mathf.Clamp01(value);}
        }

        private enum Cue { Click, Select, Confirm, Reject, Complete, Build, Motor, Drive, Rocket, LightShot, HeavyShot, Cannon, Blast }
        private static readonly string[] CueFiles={"click_002","select_002","confirmation_002","error_003","maximize_006",
            "impactMetal_002","engineCircular_003","spaceEngineSmall_002","thrusterFire_001","laserSmall_001",
            "laserLarge_001","explosionCrunch_001","lowFrequency_explosion_000"};
        private readonly AudioClip[] sounds=new AudioClip[CueFiles.Length];
        private readonly float[] nextCue=new float[CueFiles.Length];
        private readonly AudioSource[] voices=new AudioSource[9];
        private AudioSource score;
        private float saveAudioAt=-1;
        private GameSimulation heardSimulation;
        private long heardEvent;
        private readonly List<SimCommand> audibleOrders=new List<SimCommand>();

        private void InitializeAudio()
        {
            sceneCamera.gameObject.AddComponent<AudioListener>();
            // A private test desktop still shares the user's physical speakers.
            if(PrototypeSmokeRunner.IsRequested)AudioListener.volume=0;
            for(int i=0;i<sounds.Length;i++)sounds[i]=Resources.Load<AudioClip>("Audio/"+CueFiles[i]);
            for(int i=0;i<voices.Length;i++)voices[i]=NewAudioSource();
            score=NewAudioSource();
            score.clip=Resources.Load<AudioClip>("Audio/MyVeryOwnDeadShip");
            score.loop=true;
            ApplyAudioMix();
            if(score.clip!=null)score.Play();
        }
        private AudioSource NewAudioSource()
        {
            var source=gameObject.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.spatialBlend=0;
            return source;
        }
        private void ApplyAudioMix()
        {
            if(score==null)return;
            var mix=presentation.Audio;
            float master=mix.Muted?0:mix.Master;
            score.volume=master*mix.Music;
            foreach(var source in voices)source.volume=master*mix.Effects;
        }
        private void PlayCue(Cue cue,float gain=.65f,float pan=0)
        {
            int i=(int)cue;
            if(score==null || sounds[i]==null || presentation.Audio.Muted || presentation.Audio.Master*presentation.Audio.Effects<=0 ||
                Time.unscaledTime<nextCue[i])return;
            // Reserve two voices for interface feedback when several units fire together.
            bool interfaceCue=cue<=Cue.Complete;
            int start=interfaceCue?0:2, end=interfaceCue?2:voices.Length;
            for(int j=start;j<end;j++)
            {
                var voice=voices[j];
                if(voice.isPlaying)continue;
                voice.panStereo=pan;
                bool engine=cue==Cue.Motor || cue==Cue.Drive || cue==Cue.Rocket;
                nextCue[i]=Time.unscaledTime+(engine?sounds[i].length:.10f);
                voice.PlayOneShot(sounds[i],gain);
                return;
            }
        }
        private void WorldCue(Cue cue,Vector3 position,float gain)
        {
            if(menuOpen || settingsOpen || viewFlightActive || !hasSession)return;
            Vector3 pixel=openPlanetId==0?sceneCamera.WorldToScreenPoint(position):SurfacePixel(position);
            if(pixel.z<=0 || !sceneCamera.pixelRect.Contains(pixel))return;
            float pan=(pixel.x-sceneCamera.pixelRect.center.x)/sceneCamera.pixelRect.width;
            PlayCue(cue,gain,pan);
        }
        private void SyncAudioSession()
        {
            if(heardSimulation==simulation)return;
            heardSimulation=simulation;
            heardEvent=simulation.State.NextEventId-1;
            audibleOrders.Clear();
            foreach(var voice in voices)if(voice!=null)voice.Stop();
        }
        private void UpdateAudioFeedback()
        {
            SyncAudioSession();
            var state=simulation.State;
            for(int i=audibleOrders.Count-1;i>=0;i--)
            {
                var order=audibleOrders[i];
                var result=state.CommandResults.Find(r=>r.CommandId==order.Id);
                if(result==null && state.PendingCommands.Exists(c=>c.Id==order.Id))continue;
                audibleOrders.RemoveAt(i);
                if(result!=null)PlayOrderCue(order,result.Success);
            }
            if(heardEvent>=state.NextEventId-1)return;
            foreach(var notice in state.Events)
                if(notice.Id>heardEvent && notice.FactionId==PlayerFactionId &&
                    (notice.Code=="ResearchCompleted" || notice.Code=="BuildingCompleted" && notice.PlanetId==openPlanetId))
                    PlayCue(Cue.Complete,.55f);
            heardEvent=state.NextEventId-1;
        }
        private void PlayOrderCue(SimCommand order,bool success)
        {
            if(!success){PlayCue(Cue.Reject);return;}
            switch(order.Kind)
            {
                case CommandKind.PlaceBuilding: case CommandKind.DemolishBuilding:
                    PlayCue(Cue.Build);break;
                case CommandKind.MoveUnit: case CommandKind.PatrolUnit:
                    var unit=simulation.FindPlanet(order.PlanetId)?.Units.Find(u=>u.Id==order.ActorId);
                    PlayCue(unit!=null && Definitions.Producer(unit.Kind)==BuildingKind.VehicleFactory?Cue.Motor:Cue.Confirm,.52f);break;
                case CommandKind.MoveShipPosition: case CommandKind.FlyShip: case CommandKind.PatrolShip:
                    PlayCue(Cue.Drive,.45f);break;
                default: PlayCue(Cue.Confirm,.5f);break;
            }
        }
        private void DrawAudioSettings()
        {
            var mix=presentation.Audio;
            if(WorkspaceButton(mix.Muted?"Ton einschalten · derzeit stumm":"Stummschalten · Ton ist an",mix.Muted))
                ChangeAudioMix(mix.Master,mix.Effects,mix.Music,!mix.Muted);
            float master=AudioSlider("Gesamtlautstärke",mix.Master);
            float effects=AudioSlider("Soundeffekte",mix.Effects);
            float music=AudioSlider("Hintergrundmusik",mix.Music);
            if(master!=mix.Master || effects!=mix.Effects || music!=mix.Music)ChangeAudioMix(master,effects,music,mix.Muted);
            GUILayout.Space(10);
            if(WorkspaceButton("Effekt probehören"))PlayCue(Cue.Confirm);
        }
        private float AudioSlider(string label,float value)
        {
            GUILayout.BeginHorizontal();GUILayout.Label(label,bodyStyle);GUILayout.FlexibleSpace();
            GUILayout.Label(Mathf.RoundToInt(value*100)+" %",bodyStyle);GUILayout.EndHorizontal();
            float next=GUILayout.HorizontalSlider(value,0,1);
            GUILayout.Space(12);
            return Mathf.Round(next*100)/100;
        }
        internal void ChangeAudioMix(float master,float effects,float music,bool muted)
        {
            var mix=presentation.Audio;
            mix.Master=master;mix.Effects=effects;mix.Music=music;mix.Muted=muted;
            mix.Normalize();ApplyAudioMix();saveAudioAt=Time.unscaledTime+.35f;
        }
        private void FlushAudioSettings()
        {
            if(saveAudioAt<0)return;
            saveAudioAt=-1;SavePresentationSettings();
        }
    }
}
