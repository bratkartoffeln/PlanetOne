using System;
using System.IO;
using PlanetOne.Core;

namespace PlanetOne.Platform
{
    // Each earned chapter has its own permanent marker, independent of replaceable save slots.
    public sealed class CampaignProgress
    {
        private readonly string directory;
        public int Completed { get; private set; }

        public CampaignProgress(string root)
        {
            directory=Path.Combine(root,"Campaign");
            Completed=File.Exists(Marker(2))?2:File.Exists(Marker(1))?1:0;
        }

        public bool CanStart(MissionId id) => id!=MissionId.VesperConvoy || Completed>=1;
        private string Marker(int chapter) => Path.Combine(directory,"chapter-"+chapter+".complete");

        public void Observe(GameState state)
        {
            int earned=state.Mission==MissionId.FirstHarvest && state.MissionResult==MissionResult.Won?1:
                state.Mission==MissionId.VesperConvoy?(state.MissionResult==MissionResult.Won?2:1):0;
            if (earned<=Completed) return;
            Directory.CreateDirectory(directory);
            using (File.Open(Marker(earned),FileMode.OpenOrCreate,FileAccess.Write,FileShare.ReadWrite)) { }
            Completed=earned;
        }
    }
}
