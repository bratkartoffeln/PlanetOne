using UnityEngine;
using PlanetOne.Core;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private enum MusicScene { Title, Space, Survey, Colony, GroundBattle, SpaceBattle, Victory, Defeat }
        private static readonly string[] TrackNames={"Aufbruch zu PlanetOne","Zwischen den Welten","Stille Kartografie",
            "Lichter der Kolonie","Feuerlinie","Alarm im Orbit","Jenseits des Sprungtors","MyVeryOwnDeadShip"};
        private readonly AudioClip[] scoreClips=new AudioClip[TrackNames.Length];
        private readonly float[] musicResume=new float[TrackNames.Length];
        private AudioSource outgoingScore;
        private MusicScene playingScene,combatScene;
        private float scoreFade=1,fadeFrom=1,combatHold;
        private long heardShot;
        private bool playlistOpen;
        internal void OpenPlaylist() {playlistOpen=presentation.Audio.PlaylistMode;}

        internal void SetPlaylistMode(bool enabled)
        {
            presentation.Audio.PlaylistMode=enabled;
            playlistOpen=false;
            if(score!=null)score.loop=!enabled;
            saveAudioAt=Time.unscaledTime+.35f;
        }

        internal void SelectPlaylistTrack(int index)
        {
            if(presentation.Audio.PlaylistMode && index>=0 && index<TrackNames.Length)
                StartMusic((MusicScene)index,0);
        }

        private void StartMusic(MusicScene scene,float offset)
        {
            var clip=SoundtrackClip(scene);
            if(clip==null)return;
            musicResume[(int)playingScene]=score.time;
            float incoming=Mathf.Sin(scoreFade*Mathf.PI*.5f);
            float outgoing=fadeFrom*Mathf.Cos(scoreFade*Mathf.PI*.5f);
            // A second selection can arrive before the first crossfade has finished.
            if(incoming>=outgoing || !outgoingScore.isPlaying)
            {
                var spare=outgoingScore;outgoingScore=score;score=spare;
                fadeFrom=incoming;
            }
            else fadeFrom=outgoing;
            score.Stop();
            score.clip=clip;score.volume=0;score.loop=!presentation.Audio.PlaylistMode;
            score.time=offset;score.Play();playingScene=scene;
            scoreFade=outgoingScore.isPlaying?0:1;
            ApplyAudioMix();
        }

        private AudioClip SoundtrackClip(MusicScene scene)
        {
            int i=(int)scene;
            if(scoreClips[i]==null)scoreClips[i]=Resources.Load<AudioClip>("Audio/"+TrackNames[i]);
            return scoreClips[i];
        }

        private void HearBattle(int world)
        {
            combatScene=world==0?MusicScene.SpaceBattle:MusicScene.GroundBattle;
            combatHold=12;
        }

        private MusicScene CurrentMusicScene()
        {
            if(!hasSession)return MusicScene.Title;
            var home=MissionState;
            if(home.MissionResult==MissionResult.Won || home.Winners.Contains(PlayerFactionId))return MusicScene.Victory;
            if(home.MissionResult==MissionResult.Lost || home.Winners.Count>0)return MusicScene.Defeat;
            if(combatHold>0)return combatScene;
            if(openPlanetId==0)return MusicScene.Space;
            return simulation.FindPlanet(openPlanetId)?.OwnerId==PlayerFactionId?MusicScene.Colony:MusicScene.Survey;
        }

        private void UpdateSoundtrack()
        {
            if(score==null)return;
            if(score.loop==presentation.Audio.PlaylistMode)score.loop=!presentation.Audio.PlaylistMode;
            SyncAudioSession();
            if(!menuOpen && !settingsOpen && !simulation.State.Paused)
                combatHold=Mathf.Max(0,combatHold-Time.unscaledDeltaTime);
            if(simulation.CombatPresentationSequence>heardShot)
            {
                int battleWorld=-1;
                foreach(var shot in simulation.CombatPresentationEvents)
                {
                    if(shot.Sequence<=heardShot || shot.Kind==CombatVisualKind.Explosion)continue;
                    int world=shot.ImpactVisible?shot.TargetWorld:shot.SourceWorld;
                    if(battleWorld!=openPlanetId && world>=0)battleWorld=world;
                }
                heardShot=simulation.CombatPresentationSequence;
                if(hasSession && battleWorld>=0)HearBattle(battleWorld);
            }

            if(presentation.Audio.PlaylistMode)
            {
                if(score.clip!=null && (!score.isPlaying || score.time>=score.clip.length-2f))
                    SelectPlaylistTrack(((int)playingScene+1)%TrackNames.Length);
            }
            else if(scoreFade>=1 && CurrentMusicScene()!=playingScene)
            {
                var wanted=CurrentMusicScene();
                bool peaceful=wanted==MusicScene.Space || wanted==MusicScene.Survey || wanted==MusicScene.Colony;
                bool battle=wanted==MusicScene.GroundBattle || wanted==MusicScene.SpaceBattle;
                StartMusic(wanted,peaceful?musicResume[(int)wanted]:battle?8:0);
            }
            if(scoreFade>=1)return;
            scoreFade=Mathf.MoveTowards(scoreFade,1,Time.unscaledDeltaTime/2);
            var mix=presentation.Audio;
            ApplyScoreVolume(mix.Muted?0:mix.Master*mix.Music);
            if(scoreFade>=1){outgoingScore.Stop();outgoingScore.clip=null;}
        }

        private void ApplyScoreVolume(float volume)
        {
            score.volume=volume*Mathf.Sin(scoreFade*Mathf.PI*.5f);
            outgoingScore.volume=scoreFade==1?0:volume*fadeFrom*Mathf.Cos(scoreFade*Mathf.PI*.5f);
        }
    }
}
