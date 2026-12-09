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
        private float scoreFade=1,combatHold;
        private long heardShot;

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

            var wanted=CurrentMusicScene();
            if(scoreFade>=1 && wanted!=playingScene)
            {
                var clip=SoundtrackClip(wanted);
                if(clip==null)return;
                musicResume[(int)playingScene]=score.time;
                var spare=outgoingScore;outgoingScore=score;score=spare;
                score.clip=clip;score.volume=0;
                bool peaceful=wanted==MusicScene.Space || wanted==MusicScene.Survey || wanted==MusicScene.Colony;
                bool battle=wanted==MusicScene.GroundBattle || wanted==MusicScene.SpaceBattle;
                score.time=peaceful?musicResume[(int)wanted]:battle?8:0;
                score.Play();scoreFade=0;playingScene=wanted;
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
            outgoingScore.volume=scoreFade==1?0:volume*Mathf.Cos(scoreFade*Mathf.PI*.5f);
        }
    }
}
