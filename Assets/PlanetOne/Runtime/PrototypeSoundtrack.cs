using UnityEngine;
using PlanetOne.Core;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private enum MusicScene { Title, Space, Survey, Colony, GroundBattle, SpaceBattle, Victory, Defeat }
        // The catalogue order is also the manual playlist order.
        private static readonly (string Title,MusicScene Scene)[] Tracks={
            ("Aufbruch zu PlanetOne",MusicScene.Title),("Zwischen den Welten",MusicScene.Space),
            ("Stille Kartografie",MusicScene.Survey),("Lichter der Kolonie",MusicScene.Colony),
            ("Feuerlinie",MusicScene.GroundBattle),("Alarm im Orbit",MusicScene.SpaceBattle),
            ("Jenseits des Sprungtors",MusicScene.Victory),("MyVeryOwnDeadShip",MusicScene.Defeat),
            ("Transit im Sternenlicht",MusicScene.Space),("Abfangkurs",MusicScene.SpaceBattle),
            ("Unter Sperrfeuer",MusicScene.GroundBattle)};
        private readonly AudioClip[] scoreClips=new AudioClip[Tracks.Length];
        private readonly float[] musicResume=new float[Tracks.Length];
        private readonly System.Random musicRandom=new System.Random();
        private AudioSource outgoingScore;
        private int playingTrack;
        private MusicScene combatScene;
        private float scoreFade=1,fadeFrom=1,combatHold;
        private long heardShot;
        private bool playlistOpen;
        internal void OpenPlaylist() {playlistOpen=presentation.Audio.PlaylistMode;}

        internal void SetPlaylistMode(bool enabled)
        {
            presentation.Audio.PlaylistMode=enabled;
            playlistOpen=false;
            if(score!=null)score.loop=LoopTrack(playingTrack);
            saveAudioAt=Time.unscaledTime+.35f;
        }

        internal void SelectPlaylistTrack(int index)
        {
            if(presentation.Audio.PlaylistMode && index>=0 && index<Tracks.Length)
                StartMusic(index,0);
        }

        private bool LoopTrack(int index)
        {
            if(presentation.Audio.PlaylistMode)return false;
            for(int i=0;i<Tracks.Length;i++)
                if(i!=index && Tracks[i].Scene==Tracks[index].Scene)return false;
            return true;
        }

        private void StartMusic(int index,float offset)
        {
            var clip=SoundtrackClip(index);
            if(clip==null)return;
            musicResume[playingTrack]=score.isPlaying && score.time<score.clip.length-2f?score.time:0;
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
            score.clip=clip;score.volume=0;score.loop=LoopTrack(index);
            score.time=offset;score.Play();playingTrack=index;
            scoreFade=outgoingScore.isPlaying?0:1;
            ApplyAudioMix();
        }

        private AudioClip SoundtrackClip(int i)
        {
            if(scoreClips[i]==null)scoreClips[i]=Resources.Load<AudioClip>("Audio/"+Tracks[i].Title);
            return scoreClips[i];
        }

        private int ChooseMusic(MusicScene scene)
        {
            int choice=playingTrack,count=0;
            for(int i=0;i<Tracks.Length;i++)
                if(i!=playingTrack && Tracks[i].Scene==scene && musicRandom.Next(++count)==0)choice=i;
            return choice;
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

            bool ending=!score.loop && score.clip!=null && (!score.isPlaying || score.time>=score.clip.length-2f);
            if(presentation.Audio.PlaylistMode)
            {
                if(ending && scoreFade>=1)SelectPlaylistTrack((playingTrack+1)%Tracks.Length);
            }
            else if(scoreFade>=1)
            {
                var wanted=CurrentMusicScene();
                if(wanted!=Tracks[playingTrack].Scene || ending)
                {
                    int next=ChooseMusic(wanted);
                    bool battle=wanted==MusicScene.GroundBattle || wanted==MusicScene.SpaceBattle;
                    bool peaceful=wanted==MusicScene.Space || wanted==MusicScene.Survey || wanted==MusicScene.Colony;
                    StartMusic(next,battle && wanted!=Tracks[playingTrack].Scene?8:peaceful?musicResume[next]:0);
                }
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
