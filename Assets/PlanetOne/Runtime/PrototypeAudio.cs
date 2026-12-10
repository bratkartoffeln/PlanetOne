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
            public bool PlaylistMode;
            public void Normalize()
            {
                Master=Level(Master,.8f); Effects=Level(Effects,.8f); Music=Level(Music,.28f);
            }
            private static float Level(float value,float fallback)
            {return float.IsNaN(value)||float.IsInfinity(value)?fallback:Mathf.Clamp01(value);}
        }

        private enum Cue { Click, Select, Confirm, Reject, Complete, Build, Motor, FlightConfirm, Rocket, LightHit, HeavyHit, CannonHit, Shot, Miss, Blast, Laser, Missile }
        private static readonly string[] CueFiles={"click_002","select_002","confirmation_002","error_003","maximize_006",
            "impactMetal_002","TrackRoll","FlightConfirm","LaunchJet","laserSmall_001",
            "laserLarge_001","explosionCrunch_001","impactMetal_000","SoilImpact","HullBlast","PulseLaser","MissileIgnition"};
        private readonly AudioClip[] sounds=new AudioClip[CueFiles.Length];
        private readonly float[] nextCue=new float[CueFiles.Length];
        private readonly AudioSource[] voices=new AudioSource[12];
        private readonly float[] voiceGain=new float[12];
        private AudioSource score,flightWind;
        private float windLevel;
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
            for(int i=0;i<voices.Length;i++){voices[i]=NewAudioSource();voiceGain[i]=1;}
            score=NewAudioSource();
            outgoingScore=NewAudioSource();
            score.loop=!presentation.Audio.PlaylistMode;
            score.clip=SoundtrackClip(MusicScene.Title);
            flightWind=NewAudioSource();
            flightWind.clip=Resources.Load<AudioClip>("Audio/FlightAir");
            flightWind.loop=true;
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
            ApplyScoreVolume(master*mix.Music);
            for(int i=0;i<voices.Length;i++)voices[i].volume=master*mix.Effects*voiceGain[i];
            flightWind.volume=master*mix.Effects*windLevel;
        }
        private void UpdateFlightSound()
        {
            float strength=0;
            if(hasSession && !menuOpen && !settingsOpen)
            {
                if(crossingBetweenWorlds)strength=.8f;
                else if(viewFlightActive)strength=Mathf.Sin(Mathf.PI*flightProgress);
                else if(flyingToHeadquarters)strength=.45f*Mathf.Sin(Mathf.PI*Mathf.Clamp01((Time.unscaledTime-hqStartTime)/.8f));
                else if(planetFocusAnimating && planetViews.TryGetValue(focusedPlanetId,out var planet))
                    strength=.5f*Mathf.Clamp01(Vector3.Distance(planetFocusFrom,planet.position)/Mathf.Max(1,spaceZoom))*
                        Mathf.Sin(Mathf.PI*Mathf.Clamp01((Time.unscaledTime-planetFocusStarted)/PlanetFocusDuration));
            }
            windLevel=Mathf.MoveTowards(windLevel,.18f*Mathf.Clamp01(strength),Time.unscaledDeltaTime*.65f);
            var mix=presentation.Audio;
            flightWind.volume=mix.Muted?0:windLevel*mix.Master*mix.Effects;
            if(flightWind.volume>.0002f)
            {
                if(!flightWind.isPlaying && flightWind.clip!=null)flightWind.Play();
            }
            else if(flightWind.isPlaying)flightWind.Stop();
        }
        private void PlayCue(Cue cue,float gain=.65f,float pan=0)
        {
            int i=(int)cue;
            if(score==null || sounds[i]==null || presentation.Audio.Muted || presentation.Audio.Master*presentation.Audio.Effects<=0 ||
                Time.unscaledTime<nextCue[i])return;
            // Separate budgets keep impacts and destruction audible under sustained fire.
            bool impact=cue==Cue.LightHit || cue==Cue.HeavyHit || cue==Cue.CannonHit || cue==Cue.Miss;
            int start=cue<=Cue.Complete?0:cue==Cue.Blast?10:impact?7:2;
            int end=start==0?2:start==2?7:start==7?10:voices.Length;
            for(int j=start;j<end;j++)
            {
                var voice=voices[j];
                if(voice.isPlaying)continue;
                voice.panStereo=pan;
                bool spaced=cue==Cue.Motor || cue==Cue.FlightConfirm || cue==Cue.Rocket;
                nextCue[i]=Time.unscaledTime+(spaced?Mathf.Max(2.5f,sounds[i].length):.08f);
                voiceGain[j]=gain;
                voice.volume=presentation.Audio.Master*presentation.Audio.Effects*gain;
                voice.clip=sounds[i];
                voice.Play();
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
            heardShot=simulation.CombatPresentationSequence;
            combatHold=0;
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
            {
                if(notice.Id<=heardEvent || notice.FactionId!=PlayerFactionId)continue;
                if(notice.Code=="ResearchCompleted" || notice.Code=="BuildingCompleted" && notice.PlanetId==openPlanetId)
                    PlayCue(Cue.Complete,.55f);
                if(notice.Code=="ShipUnderAttack")HearBattle(0);
                if(notice.Code=="OrbitalWarning" || notice.Code=="EnemyDescent")HearBattle(notice.PlanetId);
            }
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
                    PlayCue(unit!=null && Definitions.Producer(unit.Kind)==BuildingKind.VehicleFactory?Cue.Motor:Cue.Confirm,.32f);break;
                case CommandKind.MoveShipPosition: case CommandKind.FlyShip: case CommandKind.PatrolShip:
                case CommandKind.AttackShip: case CommandKind.GuardPlanet:
                    PlayCue(Cue.FlightConfirm,.16f);break;
                default: PlayCue(Cue.Confirm,.5f);break;
            }
        }
        private void DrawAudioSettings()
        {
            var mix=presentation.Audio;
            if(mix.PlaylistMode && playlistOpen)
            {
                GUILayout.Label("Titel zum Abspielen wählen",bodyStyle);
                for(int i=0;i<TrackNames.Length;i+=2)
                {
                    GUILayout.BeginHorizontal();
                    for(int j=i;j<Math.Min(i+2,TrackNames.Length);j++)
                        if(WorkspaceButton(TrackNames[j],(int)playingScene==j))SelectPlaylistTrack(j);
                    GUILayout.EndHorizontal();
                }
                if(WorkspaceButton("Zurück zu Audio"))playlistOpen=false;
                return;
            }
            if(WorkspaceButton(mix.Muted?"Ton einschalten · derzeit stumm":"Stummschalten · Ton ist an",mix.Muted))
                ChangeAudioMix(mix.Master,mix.Effects,mix.Music,!mix.Muted);
            float master=AudioSlider("Gesamtlautstärke",mix.Master);
            float effects=AudioSlider("Soundeffekte",mix.Effects);
            float music=AudioSlider("Hintergrundmusik",mix.Music);
            if(master!=mix.Master || effects!=mix.Effects || music!=mix.Music)ChangeAudioMix(master,effects,music,mix.Muted);
            if(score!=null && score.clip!=null)GUILayout.Label("Musik · "+score.clip.name,bodyStyle);
            bool situational=GUILayout.Toggle(!mix.PlaylistMode," Situationsbedingte Hintergrundmusik",GUILayout.MinHeight(UiRowHeight()));
            if(situational==mix.PlaylistMode)SetPlaylistMode(!situational);
            GUILayout.BeginHorizontal();
            if(mix.PlaylistMode && WorkspaceButton("Playlist öffnen"))OpenPlaylist();
            if(WorkspaceButton("Effekt probehören"))PlayCue(Cue.Confirm);
            GUILayout.EndHorizontal();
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
