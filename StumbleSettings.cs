using UnityEngine;

namespace Stumble
{
    /// <summary>
    /// Settings saved by the Modding API to Stumble.GlobalSettings.json in the
    /// game's save folder. The in-game menu offers Knight Clumsiness, Wall
    /// Clumsiness, Multiplayer Help-Ups and DetailedLogging; everything else is
    /// changed in that file. Delete it to restore defaults.
    /// </summary>
    public class StumbleSettings
    {
        // The clumsiness levels and the average seconds of running on the
        // ground between trips for each. Retune the numbers here.
        public static readonly string[] ClumsinessLevels = { "Low", "Medium", "High", "Very High" };
        private static readonly float[] ClumsinessSeconds = { 30f, 15f, 8f, 4f };

        // The chance of stumbling at the end of each dash along the ground,
        // per clumsiness level. Retune the numbers here too.
        private static readonly float[] ClumsinessDashChance = { 0.05f, 0.10f, 0.20f, 0.35f };
        private const int DefaultClumsiness = 1; // Medium

        /// <summary>How clumsy the Knight is: Low, Medium, High or Very High.</summary>
        public string KnightClumsiness = ClumsinessLevels[DefaultClumsiness];

        // The wall clumsiness levels and the average seconds of clinging to a
        // wall between slips for each. Clinging comes in short bursts, so these
        // are much shorter than the trip timings. Retune the numbers here.
        public static readonly string[] WallClumsinessLevels = { "Off", "Low", "Medium", "High", "Very High" };
        private static readonly float[] WallClumsinessSeconds = { 0f, 20f, 10f, 5f, 2f };

        // The chance of slipping each time the Knight catches a wall, per wall
        // clumsiness level. This is what catches fast wall-jump climbs, where
        // each wall is touched too briefly for the timing above to matter.
        private static readonly float[] WallClumsinessGrabChance = { 0f, 0.03f, 0.06f, 0.12f, 0.25f };
        private const int DefaultWallClumsiness = 2; // Medium

        /// <summary>How often the Knight loses their grip on walls: Off, Low, Medium, High or Very High.</summary>
        public string WallClumsiness = WallClumsinessLevels[DefaultWallClumsiness];

        /// <summary>
        /// Seconds after a wall slip during which the Knight can't grab a wall
        /// or wall-jump. Landing ends it sooner.
        /// </summary>
        public float SlipNoGrabTime = 0.5f;

        /// <summary>
        /// Seconds at the start of that window (the startle) during which
        /// double jumps don't work either, so a jump pressed out of habit as
        /// the Knight slips doesn't save them. Never longer than
        /// SlipNoGrabTime. 0 turns it off.
        /// </summary>
        public float SlipNoDoubleJumpTime = 0.25f;

        /// <summary>
        /// Sound played when the Knight slips off a wall: one of the Knight's
        /// own sound names, or any loaded sound clip's name, as listed in
        /// Stumble.Sounds.txt (written with DetailedLogging on). Blank plays
        /// nothing. The default, sword_hit_reject, is the "tink" of the nail
        /// bouncing off something it can't cut.
        /// </summary>
        public string SlipSound = "sword_hit_reject";

        /// <summary>
        /// Effect shown where the Knight loses their grip: "Tink" (the spark
        /// the nail makes off something it can't cut; the wall puff stands in
        /// until the game has loaded one), the name of one of the Knight's
        /// effects (such as "Wall Puff", listed in ModLog.txt with
        /// DetailedLogging on), or blank for none.
        /// </summary>
        public string SlipEffect = "Tink";

        /// <summary>
        /// Multiplayer (HKMP): on a server, fallen Knights stay down longer and
        /// can be helped up by other players. Every player on the server needs
        /// it on to connect. Takes effect when the game starts.
        /// </summary>
        public bool MultiplayerHelpUps = false;

        /// <summary>
        /// Multiplayer: seconds on the ground before a fallen Knight can get up
        /// alone, while connected to a server, whether or not anyone is nearby.
        /// </summary>
        public float MultiplayerLieTime = 30f;

        /// <summary>Multiplayer: seconds of holding Up next to a fallen Knight to help them up.</summary>
        public float HelpUpTime = 1.5f;

        /// <summary>
        /// Minimum seconds on the ground before a left/right press stands the
        /// Knight up, counted from the impact (when the trip thud plays, or
        /// the landing after a tumble).
        /// </summary>
        public float MinLieTime = 0.35f;

        /// <summary>Play the stand-up animation in reverse as a fall before lying down.</summary>
        public bool FallAnimation = true;

        /// <summary>How much faster than the stand-up animation the fall plays.</summary>
        public float FallSpeed = 1.5f;

        /// <summary>
        /// Collapse runs of repeated frames (held poses, like the kneeling
        /// pause) to a single frame in the fall.
        /// </summary>
        public bool FallSkipHolds = true;

        /// <summary>
        /// Frames of the stand-up clip to leave out of the fall, e.g. "6-11" or
        /// "6-11, 14". Numbers match the frame list written to ModLog.txt
        /// (with DetailedLogging on).
        /// </summary>
        public string FallSkipFrames = "4-15";

        /// <summary>
        /// Frames to leave off the start of the fall when the Knight trips
        /// while walking in a walk zone like Dirtmouth. They walk almost
        /// upright, so the fall starts from its first frame.
        /// </summary>
        public int FallStartWalking = 0;

        /// <summary>
        /// Frames to leave off the start of the fall when the Knight trips
        /// while running, at the end of a dash, or walking with the Quick Map
        /// out (putting it away, they lean over the same way). The first
        /// frames are upright, and they already lean forward.
        /// </summary>
        public int FallStartRunning = 3;

        /// <summary>
        /// Frames to leave off the start of the fall when the Knight trips
        /// while sprinting (faster than running, as with Sprintmaster), when
        /// they lean further forward still.
        /// </summary>
        public int FallStartSprinting = 4;

        /// <summary>
        /// Seconds the Knight keeps sliding forward after tripping, slowing to
        /// a stop. 0 turns the slide off.
        /// </summary>
        public float SlideTime = 0.75f;

        /// <summary>
        /// True: a slide carries the Knight off ledges, and they drop and crash
        /// to the floor (TumbleFallClip, TumbleLandClip). False: the slide
        /// stops at the edge.
        /// </summary>
        public bool TumbleOffEdges = true;

        /// <summary>
        /// Play a soft landing sound when a tumble drops a short way. Long
        /// falls get the game's own heavy thud either way.
        /// </summary>
        public bool LandingSounds = true;

        /// <summary>Play the soft landing thud when the Knight hits the floor on every trip.</summary>
        public bool TripThud = true;

        /// <summary>Spawn the game's landing dust where the Knight hits the floor.</summary>
        public bool ImpactDust = true;

        /// <summary>
        /// Play the trip thud this many animation frames before the fall
        /// animation ends, to line it up with the moment the body visibly hits
        /// the floor. 0 plays it as the lying pose starts.
        /// </summary>
        public int ThudFramesEarly = 3;

        /// <summary>Knight animation played while tripped.</summary>
        public string LyingClip = "Prostrate";

        /// <summary>Knight animation played when standing back up (and reversed for the fall). Blank skips it.</summary>
        public string RiseClip = "Prostrate Rise";

        /// <summary>
        /// Knight animation played while a tumble carries them through the air:
        /// the game's own drop after a spell pickup (as after Vengeful Spirit in
        /// the Ancestral Mound). Blank keeps the lying pose in the air.
        /// </summary>
        public string TumbleFallClip = "Collect Magical Fall";

        /// <summary>
        /// Knight animation played once when a tumble lands: the game's own
        /// crash to the floor that follows that drop. Blank goes straight to
        /// the lying pose.
        /// </summary>
        public string TumbleLandClip = "Collect Magical Land";

        /// <summary>
        /// The drop and crash animations are drawn facing the other way from
        /// the Knight's other animations. True mirrors them while they play, so
        /// the Knight leads with their head in the direction they're moving.
        /// </summary>
        public bool TumbleMirror = true;

        /// <summary>
        /// Seconds for each part of the in-between frames into the drop when a
        /// tumble goes over a ledge: the rest of the fall to the floor, and the
        /// crash played backwards (peeling the Knight up into the drop). 0 cuts
        /// straight to the drop.
        /// </summary>
        public float TumbleTransitionTime = 0.12f;

        /// <summary>
        /// Write extra detail to ModLog.txt: the stand-up animation's frame
        /// list, what the Knight lands on, and areas re-entered after a trip.
        /// Warnings and important events are always logged.
        /// </summary>
        public bool DetailedLogging = false;

        /// <summary>
        /// Which version of these settings the file was saved with, so older
        /// files can be brought up to date once. Leave it alone.
        /// </summary>
        public int SettingsVersion = 0;

        /// <summary>The version written to the settings file on save.</summary>
        public const int CurrentSettingsVersion = 1;

        /// <summary>
        /// Brings a settings file from an older version up to date: a default
        /// that changed is updated only if the file still has the old default,
        /// so values players chose themselves are kept.
        /// </summary>
        private void UpdateFromOlderVersion()
        {
            // v0.4 put the third stand-up frame back into the fall.
            if (SettingsVersion < 1 && FallSkipFrames == "3-15") FallSkipFrames = "4-15";
            SettingsVersion = CurrentSettingsVersion;
        }

        /// <summary>Keeps hand-edited values in a safe range.</summary>
        public void Validate()
        {
            UpdateFromOlderVersion();
            KnightClumsiness = ClumsinessLevels[ClumsinessIndex()];
            WallClumsiness = WallClumsinessLevels[WallClumsinessIndex()];
            SlipNoGrabTime = Mathf.Clamp(SlipNoGrabTime, 0.05f, 5f);
            SlipNoDoubleJumpTime = Mathf.Clamp(SlipNoDoubleJumpTime, 0f, SlipNoGrabTime);
            if (SlipSound == null) SlipSound = "";
            if (SlipEffect == null) SlipEffect = "";
            MinLieTime = Mathf.Clamp(MinLieTime, 0f, 5f);
            MultiplayerLieTime = Mathf.Clamp(MultiplayerLieTime, 0f, 600f);
            HelpUpTime = Mathf.Clamp(HelpUpTime, 0f, 10f);
            FallSpeed = Mathf.Clamp(FallSpeed, 0.25f, 10f);
            SlideTime = Mathf.Clamp(SlideTime, 0f, 2f);
            ThudFramesEarly = Mathf.Clamp(ThudFramesEarly, 0, 30);
            if (FallSkipFrames == null) FallSkipFrames = "";
            FallStartWalking = Mathf.Clamp(FallStartWalking, 0, 30);
            FallStartRunning = Mathf.Clamp(FallStartRunning, 0, 30);
            FallStartSprinting = Mathf.Clamp(FallStartSprinting, 0, 30);
            if (LyingClip == null) LyingClip = "";
            if (RiseClip == null) RiseClip = "";
            if (TumbleFallClip == null) TumbleFallClip = "";
            TumbleTransitionTime = Mathf.Clamp(TumbleTransitionTime, 0f, 1f);
            if (TumbleLandClip == null) TumbleLandClip = "";
        }

        // Methods rather than properties, so they aren't written to the
        // settings file and the numbers stay out of sight.

        /// <summary>
        /// Position of KnightClumsiness in ClumsinessLevels. Ignores case and
        /// spacing; anything unrecognised counts as Medium.
        /// </summary>
        public int ClumsinessIndex() => LevelIndex(KnightClumsiness, ClumsinessLevels, DefaultClumsiness);

        /// <summary>Average seconds of running on the ground between trips at this clumsiness.</summary>
        public float AverageTripSeconds() => ClumsinessSeconds[ClumsinessIndex()];

        /// <summary>Chance of stumbling when a dash along the ground ends, at this clumsiness.</summary>
        public float DashTripChance() => ClumsinessDashChance[ClumsinessIndex()];

        /// <summary>Position of WallClumsiness in WallClumsinessLevels; anything unrecognised counts as Medium.</summary>
        public int WallClumsinessIndex() => LevelIndex(WallClumsiness, WallClumsinessLevels, DefaultWallClumsiness);

        /// <summary>
        /// Average seconds of clinging to a wall between slips at this wall
        /// clumsiness, or 0 when slips are off.
        /// </summary>
        public float AverageSlipSeconds() => WallClumsinessSeconds[WallClumsinessIndex()];

        /// <summary>Chance of slipping each time the Knight catches a wall, at this wall clumsiness.</summary>
        public float GrabSlipChance() => WallClumsinessGrabChance[WallClumsinessIndex()];

        private static int LevelIndex(string value, string[] levels, int fallback)
        {
            string wanted = (value ?? "").Replace(" ", "").ToLowerInvariant();
            for (int i = 0; i < levels.Length; i++)
                if (levels[i].Replace(" ", "").ToLowerInvariant() == wanted) return i;
            return fallback;
        }
    }
}
