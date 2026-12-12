using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GlobalEnums;
using Modding;
using UnityEngine;

namespace Stumble
{
    /// <summary>
    /// Every so often while the Knight is running on the ground, they trip:
    /// they fall over, slide, and lie flat until the player presses left or
    /// right, then get back up. How often is set by Knight Clumsiness.
    ///
    /// The mod is split across files by topic:
    ///   StumbleMod.cs         start-up, game hooks, starting and ending a trip
    ///   StumbleSequence.cs    one trip from start to finish, and its safety checks
    ///   StumbleEffects.cs     the fall animation, sounds and dust
    ///   StumbleDiagnostics.cs log output for troubleshooting
    ///   StumbleSlip.cs        wall slips and the effect where the grip goes
    ///   StumbleMultiplayer.cs helping each other up in multiplayer (HKMP)
    ///   StumbleHkmp.cs        the HKMP add-on itself; only runs with HKMP installed
    ///   StumbleMenu.cs        the in-game options menu
    ///   StumbleSettings.cs    the settings and their defaults
    /// </summary>
    public partial class StumbleMod : Mod, ITogglableMod, IGlobalSettings<StumbleSettings>, IMenuMod
    {
        private StumbleSettings _settings = new StumbleSettings();

        // The trip in progress, or null. Everything about one trip lives in
        // this object, so each trip starts fresh and ending one is one step.
        private ActiveTrip _trip;

        public StumbleMod() : base("Stumble") { }

        public override string GetVersion() => "0.4.0.0";

        // ---- Lifecycle -----------------------------------------------------

        /// <summary>
        /// Objects for the Modding API to load from other areas at start-up,
        /// behind the loading screen: the tinkable spikes whose spark plays on
        /// a wall slip (see StumbleSlip.cs).
        /// </summary>
        public override List<(string, string)> GetPreloadNames()
        {
            var preloads = new List<(string, string)>();
            string scene = TinkSourceScene();
            if (scene != null) preloads.Add((scene, TinkSourcePath));
            return preloads;
        }

        public override void Initialize(Dictionary<string, Dictionary<string, GameObject>> preloadedObjects)
        {
            TakeTinkSparkFromPreload(preloadedObjects);
            SetUpMultiplayer();
            Initialize();
        }

        public override void Initialize()
        {
            // Unsubscribe first, guarding against a double subscription if the
            // mod is toggled back on.
            ModHooks.HeroUpdateHook -= OnHeroUpdate;
            ModHooks.HeroUpdateHook += OnHeroUpdate;
            ModHooks.AfterTakeDamageHook -= OnAfterTakeDamage;
            ModHooks.AfterTakeDamageHook += OnAfterTakeDamage;
            ModHooks.BeforeSceneLoadHook -= OnBeforeSceneLoad;
            ModHooks.BeforeSceneLoadHook += OnBeforeSceneLoad;
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged += OnActiveSceneChanged;
            InstallGrabHooks();
            On.HeroController.RelinquishControl -= OnRelinquishControl;
            On.HeroController.RelinquishControl += OnRelinquishControl;
            On.HeroController.RegainControl -= OnRegainControl;
            On.HeroController.RegainControl += OnRegainControl;
            On.HeroController.StartAnimationControl -= OnStartAnimationControl;
            On.HeroController.StartAnimationControl += OnStartAnimationControl;
            On.HeroController.CanQuickMap -= OnCanQuickMap;
            On.HeroController.CanQuickMap += OnCanQuickMap;
            On.HeroController.CanOpenInventory -= OnCanOpenInventory;
            On.HeroController.CanOpenInventory += OnCanOpenInventory;
        }

        public void Unload()
        {
            ModHooks.HeroUpdateHook -= OnHeroUpdate;
            ModHooks.AfterTakeDamageHook -= OnAfterTakeDamage;
            ModHooks.BeforeSceneLoadHook -= OnBeforeSceneLoad;
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            On.HeroController.RelinquishControl -= OnRelinquishControl;
            On.HeroController.RegainControl -= OnRegainControl;
            On.HeroController.StartAnimationControl -= OnStartAnimationControl;
            On.HeroController.CanQuickMap -= OnCanQuickMap;
            On.HeroController.CanOpenInventory -= OnCanOpenInventory;

            // Switched off mid-trip: hand the Knight back. Any no-grab window
            // after a wall slip ends too.
            EndTrip(_trip, TripEnd.StandUp);
            EndGrabLockout();
            RemoveGrabHooks();
            SetMenuButtonsBlocked(false);
        }

        // ---- Settings ------------------------------------------------------

        public void OnLoadGlobal(StumbleSettings s)
        {
            _settings = s ?? new StumbleSettings();
            _settings.Validate();
        }

        public StumbleSettings OnSaveGlobal()
        {
            _settings.SettingsVersion = StumbleSettings.CurrentSettingsVersion;
            return _settings;
        }

        // ---- Starting a trip or a slip --------------------------------------

        private void OnHeroUpdate()
        {
            HeroController hc = HeroController.instance;
            if (hc == null) return;

            // Tracked every frame, so a dash's start and end are never missed.
            bool groundDashJustEnded = TrackDash(hc);

            // A trip whose Knight was destroyed (quit to menu, etc.) died with them.
            if (_trip != null && _trip.Hero == null)
            {
                _trip = null;
                SetMenuButtonsBlocked(false);
                TellOthers(TripPhase.Up);
            }

            // Multiplayer: status updates, other players' trips, and helping a fallen player up.
            if (_coop != null) _coop.Tick(hc, CanHelpNow(hc));

            if (_trip != null) return;

            // The no-grab window after a wall slip: ends on landing or when time is up.
            UpdateGrabLockout(hc);

            // Catching a wall: one roll for a slip, however briefly they touch it.
            if (WallContactBegan(hc) && Random.value < _settings.GrabSlipChance())
            {
                StartSlip(hc);
                return;
            }

            // Clinging to a wall: roll for a slip instead of a trip.
            if (IsClingingToWall(hc))
            {
                if (SlipRollSucceeds()) StartSlip(hc);
                return;
            }

            // A dash along the ground just finished: one roll for a stumble.
            if (groundDashJustEnded && CanTripAfterDash(hc))
            {
                if (Random.value < _settings.DashTripChance()) StartTrip(hc, afterDash: true);
                return;
            }

            if (!IsRunningOnGround(hc) && !IsMapWalking(hc))
            {
                if (_settings.DetailedLogging) LogMapWalkMissOnce(hc);
                return;
            }
            if (!TripRollSucceeds()) return;

            StartTrip(hc);
        }

        // ---- Stumbling out of a dash ---------------------------------------

        private bool _wasDashing;
        private bool _dashStartedOnGround;

        /// <summary>
        /// Watches the dash (Mothwing or Shade Cloak) start and end. Returns
        /// true on the frame a dash that started on the ground finishes with
        /// the Knight still on the ground.
        /// </summary>
        private bool TrackDash(HeroController hc)
        {
            bool dashing = hc.cState.dashing;
            bool groundDashEnded = false;

            if (dashing && !_wasDashing) _dashStartedOnGround = hc.cState.onGround;
            else if (!dashing && _wasDashing) groundDashEnded = _dashStartedOnGround && hc.cState.onGround;

            _wasDashing = dashing;
            return groundDashEnded;
        }

        /// <summary>
        /// Whether a trip can start right after a dash: on the ground, with the
        /// player in control, and nothing else going on.
        /// </summary>
        private static bool CanTripAfterDash(HeroController hc)
        {
            HeroControllerStates s = hc.cState;
            return hc.acceptingInput
                && !hc.controlReqlinquished
                && s.onGround
                && !s.focusing
                && !s.recoiling
                && !s.transitioning
                && !s.dead
                && !s.hazardDeath
                && !s.hazardRespawning
                && !s.isPaused;
        }

        /// <summary>
        /// This frame's roll. The chance is scaled to how long the frame took,
        /// so trips average one per AverageTripSeconds() of running (set by the
        /// clumsiness level) at any frame rate: more frames per second means a
        /// smaller chance on each. A long frame (a stutter) gets a
        /// proportionally bigger chance.
        /// </summary>
        private bool TripRollSucceeds()
        {
            float chance = 1f - Mathf.Exp(-Time.deltaTime / _settings.AverageTripSeconds());
            return Random.value < chance;
        }

        private static bool IsRunningOnGround(HeroController hc)
        {
            HeroControllerStates s = hc.cState;
            return hc.acceptingInput
                && !hc.controlReqlinquished
                && hc.hero_state == ActorStates.running
                && s.onGround
                && !s.dashing
                && !s.focusing // includes Shape of Unn's slug form
                && !s.recoiling
                && !s.transitioning
                && !s.dead
                && !s.hazardDeath
                && !s.hazardRespawning
                && !s.isPaused;
        }

        /// <summary>
        /// Walking with the quick map out. The map takes over how the Knight
        /// moves, so they don't count as running, but they're on the ground,
        /// moving, with their nose in a map. Recognised by the map-walking
        /// animation playing (any animation with "map" in its name) while they
        /// move along the ground. A trip switches the map button off, so they
        /// drop the map.
        /// </summary>
        private static bool IsMapWalking(HeroController hc)
        {
            HeroControllerStates s = hc.cState;
            if (!s.onGround || s.dashing || s.focusing || s.recoiling || s.transitioning
                || s.dead || s.hazardDeath || s.hazardRespawning || s.isPaused) return false;

            tk2dSpriteAnimator anim = hc.GetComponent<tk2dSpriteAnimator>();
            if (anim == null || !IsMapClip(anim.CurrentClip)) return false;

            Rigidbody2D body = hc.GetComponent<Rigidbody2D>();
            return body != null && Mathf.Abs(body.velocity.x) > 0.1f;
        }

        private void StartTrip(HeroController hc, bool afterDash = false)
        {
            tk2dSpriteAnimator anim = hc.GetComponent<tk2dSpriteAnimator>();
            Rigidbody2D body = hc.GetComponent<Rigidbody2D>();
            Collider2D collider = hc.GetComponent<Collider2D>();
            if (anim == null || body == null || collider == null) return;

            tk2dSpriteAnimationClip lying = anim.GetClipByName(_settings.LyingClip);
            if (lying == null)
            {
                LogClipNamesOnce(anim, _settings.LyingClip);
                return;
            }

            tk2dSpriteAnimationClip rise = null;
            if (!string.IsNullOrEmpty(_settings.RiseClip))
            {
                rise = anim.GetClipByName(_settings.RiseClip);
                if (rise == null) LogClipNamesOnce(anim, _settings.RiseClip);
            }

            var trip = new ActiveTrip(hc, body, collider, anim)
            {
                LyingClip = lying,
                RiseClip = rise,
                FallClip = _settings.FallAnimation ? StartFallPartway(GetFallClip(rise), hc, body, afterDash) : null,
                TumbleFallClip = OptionalClip(anim, _settings.TumbleFallClip),
                TumbleLandClip = OptionalClip(anim, _settings.TumbleLandClip)
            };
            _trip = trip;
            SetMenuButtonsBlocked(true);
            ResetMenuFsmTracking();
            TellOthers(TripPhase.Falling);
            hc.StartCoroutine(TripRoutine(trip));
        }

        // ---- Where the fall starts, by how fast they were going ----
        //
        // The faster the Knight moves, the further forward they lean, so the
        // fall starts further in: from the first frame when walking in a walk
        // zone like Dirtmouth (almost upright); further in when running,
        // ending a dash or putting the Quick Map away (all leaning forward);
        // further still when sprinting. Running and sprinting are told apart
        // by the game's own running speed (looked up by name, with its usual
        // value if missing).

        private enum Gait { Walking, Running, Sprinting }

        private static float _runSpeed = -1f;
        private readonly Dictionary<string, tk2dSpriteAnimationClip> _fallStarts =
            new Dictionary<string, tk2dSpriteAnimationClip>();

        private static float HeroSpeedField(HeroController hc, string name, float usual)
        {
            FieldInfo f = typeof(HeroController).GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return f != null && f.FieldType == typeof(float) ? (float)f.GetValue(hc) : usual;
        }

        private Gait GaitOf(HeroController hc, Rigidbody2D body, bool afterDash)
        {
            // Dash stumbles and Quick Map stumbles (the Knight leans over as
            // they put the map away) both use the running lean.
            if (afterDash || IsMapWalking(hc)) return Gait.Running;
            if (hc.cState.inWalkZone) return Gait.Walking;

            if (_runSpeed < 0f) _runSpeed = HeroSpeedField(hc, "RUN_SPEED", 8.3f);
            return Mathf.Abs(body.velocity.x) > _runSpeed * 1.1f ? Gait.Sprinting : Gait.Running;
        }

        /// <summary>
        /// The fall with the frames for this gait left off its start (see
        /// FallStartWalking, FallStartRunning, FallStartSprinting), always
        /// keeping at least its last two frames.
        /// </summary>
        private tk2dSpriteAnimationClip StartFallPartway(tk2dSpriteAnimationClip fall, HeroController hc, Rigidbody2D body, bool afterDash)
        {
            if (fall == null || fall.frames == null) return fall;

            Gait gait = GaitOf(hc, body, afterDash);
            int skip = gait == Gait.Sprinting ? _settings.FallStartSprinting
                : gait == Gait.Running ? _settings.FallStartRunning
                : _settings.FallStartWalking;
            skip = Mathf.Clamp(skip, 0, Mathf.Max(0, fall.frames.Length - 2));

            if (_settings.DetailedLogging)
                Log($"Tripped {(afterDash ? "ending a dash" : IsMapWalking(hc) ? "putting the map away" : gait.ToString().ToLowerInvariant())} at speed {Mathf.Abs(body.velocity.x):0.0}: the fall starts at its frame {skip + 1} of {fall.frames.Length}.");
            if (skip == 0) return fall;

            string key = $"{fall.GetHashCode()}|{skip}";
            if (_fallStarts.TryGetValue(key, out tk2dSpriteAnimationClip cached)) return cached;
            var clip = new tk2dSpriteAnimationClip
            {
                name = fall.name,
                frames = fall.frames.Skip(skip).ToArray(),
                fps = fall.fps,
                loopStart = 0,
                wrapMode = fall.wrapMode
            };
            _fallStarts[key] = clip;
            return clip;
        }

        /// <summary>
        /// One of the Knight's animations by name, or null if the setting is
        /// blank. A name that doesn't exist is logged once with every name the
        /// Knight has, and the trip goes on without it.
        /// </summary>
        private tk2dSpriteAnimationClip OptionalClip(tk2dSpriteAnimator anim, string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            tk2dSpriteAnimationClip clip = anim.GetClipByName(name);
            if (clip == null) LogClipNamesOnce(anim, name);
            else if (_settings.DetailedLogging) LogClipFramesOnce(clip);
            return clip;
        }

        // ---- Ending a trip -------------------------------------------------

        private enum TripEnd
        {
            /// <summary>Hand control back: standing up, a hit, water, the mod switched off.</summary>
            StandUp,

            /// <summary>The game is taking over: room transition, death, hazard respawn, warp.</summary>
            GameTookOver
        }

        /// <summary>
        /// Ends a trip. The only place a trip ends, whatever the reason. The
        /// trip's routine notices on its next step and stops by itself.
        /// Does nothing if this trip has already ended.
        /// </summary>
        private void EndTrip(ActiveTrip trip, TripEnd how)
        {
            if (trip == null || _trip != trip) return;

            // Clear the trip first, so the control hooks let the calls below through.
            _trip = null;
            SetTumbleMirror(trip, false); // ended mid-drop or mid-crash: face the right way again
            SetMenuButtonsBlocked(false);
            TellOthers(TripPhase.Up);

            HeroController hc = trip.Hero;
            if (hc == null) return;
            hc.StartAnimationControl();

            // A cutscene or the death sequence took control during the trip:
            // it hands control back itself when it's done.
            if (trip.ExternalHold) return;

            if (how == TripEnd.StandUp)
            {
                hc.RegainControl();
            }
            else
            {
                // Put the Knight back the way they'd be if they had never tripped,
                // then step aside. The game won't return the control the trip
                // took (it doesn't know about the trip), and a Knight left that
                // way can't attack, falls with no speed limit and can't trip.
                // RegainControl would start them moving mid-sequence, so only
                // the trip's hold is dropped.
                hc.controlReqlinquished = false;
            }
        }

        /// <summary>
        /// Runs the moment a hit lands (after the game's invincibility checks,
        /// before damage and knockback are applied). If the Knight is tripped,
        /// control goes back right now, so the game's knockback plays out
        /// exactly as it would otherwise. Hazards
        /// (spikes, acid, pits) are left to the hazard respawn, which takes
        /// control itself.
        /// </summary>
        private int OnAfterTakeDamage(int hazardType, int damageAmount)
        {
            if (hazardType <= 1) EndTrip(_trip, TripEnd.StandUp);
            return damageAmount;
        }

        /// <summary>
        /// Any scene load while tripped (a warp, for example from the
        /// Benchwarp mod, if it skips the usual room-transition route) ends
        /// the trip the same way a room transition does.
        /// </summary>
        private string OnBeforeSceneLoad(string sceneName)
        {
            if (_trip != null)
            {
                EndTrip(_trip, TripEnd.GameTookOver);
                Log($"Trip ended by a scene load ({sceneName}).");
            }
            EndGrabLockout();
            return sceneName;
        }

        // ---- Control hand-offs during a trip -------------------------------
        //
        // Cutscenes (boss intros, auto-starting dialogue) take control of the
        // Knight when they start and hand it back when they end, with no idea
        // a trip is going on. While tripped, the mod keeps hold of the Knight
        // through both: the Knight can't stand up during the cutscene, and when it
        // ends they're still down, with MinLieTime counted from that moment.
        // EndTrip clears _trip before its own calls, and the trip's own
        // RelinquishControl sets TakingControl, so those pass straight through.

        private void OnRelinquishControl(On.HeroController.orig_RelinquishControl orig, HeroController self)
        {
            if (_trip != null && !_trip.TakingControl) _trip.ExternalHold = true;
            orig(self);
        }

        private void OnRegainControl(On.HeroController.orig_RegainControl orig, HeroController self)
        {
            if (_trip != null)
            {
                // Something else is done with the Knight, but the trip still
                // has them: keep control taken.
                _trip.ExternalHold = false;
                _trip.RestartLieClock = true;
                return;
            }
            orig(self);
        }

        private void OnStartAnimationControl(On.HeroController.orig_StartAnimationControl orig, HeroController self)
        {
            // Keep the trip's animation; the game gets animation back when the
            // trip ends.
            if (_trip != null) return;
            orig(self);
        }

        // ---- Menus while down ----------------------------------------------
        //
        // While the Knight is down, the quick map, full map and inventory
        // shouldn't open. The game's map script reads the map button directly
        // rather than asking HeroController, so the buttons themselves are
        // switched off for the length of the trip and switched back on when
        // it ends. The pause menu isn't affected.
        //
        // The two HeroController checks are answered too, for anything that
        // does ask them.

        // The map and inventory buttons, by their names in the game's input
        // set. Looked up by name, so a name this game version doesn't have is
        // simply skipped.
        private static readonly string[] MenuButtonNames =
            { "quickMap", "openInventory", "openInventoryMap", "openInventoryJournal" };

        // Buttons this mod switched off, so exactly those are switched back on.
        private readonly List<object> _blockedButtons = new List<object>();
        private bool _warnedMenuButtons;

        private void SetMenuButtonsBlocked(bool blocked)
        {
            if (!blocked)
            {
                foreach (object button in _blockedButtons) SetButtonEnabled(button, true);
                _blockedButtons.Clear();
                return;
            }

            if (_blockedButtons.Count > 0) return;
            object actions = InputHandler.Instance != null ? InputHandler.Instance.inputActions : null;
            if (actions == null) return;

            var absent = new List<string>();   // not in this game version: nothing to block
            var stuck = new List<string>();    // there, but can't be switched off: a real problem
            foreach (string name in MenuButtonNames)
            {
                FieldInfo field = actions.GetType().GetField(name);
                object button = field != null ? field.GetValue(actions) : null;
                if (button == null)
                {
                    absent.Add(name);
                    continue;
                }

                // Leave alone a button something else already switched off.
                if (!IsButtonEnabled(button)) continue;
                if (SetButtonEnabled(button, false)) _blockedButtons.Add(button);
                else stuck.Add(name);
            }

            if ((absent.Count > 0 || stuck.Count > 0) && !_warnedMenuButtons)
            {
                _warnedMenuButtons = true;
                if (absent.Count > 0)
                    LogDetail("Menu buttons this game version doesn't have (nothing to block): " + string.Join(", ", absent.ToArray()));
                if (stuck.Count > 0)
                    LogWarn("Menu buttons that couldn't be switched off during trips: " + string.Join(", ", stuck.ToArray()));
            }
        }

        private static bool IsButtonEnabled(object button)
        {
            PropertyInfo enabled = button.GetType().GetProperty("Enabled");
            return enabled == null || (bool)enabled.GetValue(button, null);
        }

        private static bool SetButtonEnabled(object button, bool value)
        {
            PropertyInfo enabled = button.GetType().GetProperty("Enabled");
            if (enabled == null || !enabled.CanWrite) return false;
            enabled.SetValue(button, value, null);
            return true;
        }

        private bool OnCanQuickMap(On.HeroController.orig_CanQuickMap orig, HeroController self)
        {
            if (_trip != null) return false;
            return orig(self);
        }

        private bool OnCanOpenInventory(On.HeroController.orig_CanOpenInventory orig, HeroController self)
        {
            if (_trip != null) return false;
            return orig(self);
        }
    }
}
