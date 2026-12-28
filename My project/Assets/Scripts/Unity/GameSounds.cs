using System;
using System.Collections.Generic;
using RocketSim.Core;
using UnityEngine;

namespace RocketSim.Unity
{
    // Names match the files in Resources.
    internal enum Sound { UiClick, PartPickup, PartSnap, PartDrop, PartRemove, EngineIgnition, EngineShutdown, StageSeparation, RocketExplosion, ParachuteOpen, Touchdown, Splash }

    // All sound of the game. Loops follow the flight, short sounds start on events.
    internal sealed class GameSounds
    {
        private readonly AudioSource engine, wind, reentry, thruster, ocean, effects;
        private readonly AudioLowPassFilter engineFilter;
        private readonly Dictionary<Sound, AudioClip> clips = new Dictionary<Sound, AudioClip>();
        private RocketController watched;
        private bool wasFiring, hadParachute, wasFlying;

        public GameSounds(Transform parent)
        {
            engine = Source(parent, "EngineLoop"); wind = Source(parent, "WindLoop"); reentry = Source(parent, "ReentryLoop"); thruster = Source(parent, "ThrusterLoop"); ocean = Source(parent, "OceanLoop");
            effects = Source(parent, null);
            engineFilter = engine.gameObject.AddComponent<AudioLowPassFilter>();
            foreach (Sound sound in Enum.GetValues(typeof(Sound))) clips[sound] = Resources.Load<AudioClip>(sound.ToString());
        }
        private static AudioSource Source(Transform parent, string loop)
        {
            var go = new GameObject("Geluid " + (loop ?? "effecten")); go.transform.SetParent(parent, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false; source.spatialBlend = 0; source.loop = loop != null;
            if (loop != null) { source.clip = Resources.Load<AudioClip>(loop); source.volume = 0; }
            return source;
        }

        public void Play(Sound sound, float volume = 1)
        {
            if (clips[sound] != null) effects.PlayOneShot(clips[sound], volume);
        }

        public void StopAll()
        {
            foreach (var source in new[] { engine, wind, reentry, thruster, ocean, effects }) source.Stop();
            engine.volume = wind.volume = reentry.volume = thruster.volume = ocean.volume = 0;
            watched = null;
        }

        // Call every frame; without an active flight all loops fade out.
        public void Update(RocketController rocket, CelestialBody earth, bool active, bool airless, float reentryIntensity, bool steering, bool aboveSea)
        {
            bool alive = rocket.State != ContactState.Crashed && rocket.State != ContactState.BurnedUp;
            bool firing = active && alive && rocket.CurrentThrust > 0;
            double altitude = Math.Max(0, rocket.HeightAbove(earth));
            float air = airless ? 0 : (float)Math.Exp(-altitude / 9000);
            float speed = (float)(rocket.Velocity - CollisionManager.SurfaceVelocity(earth, rocket.Position - earth.Position)).Magnitude;
            if (active) PlayEvents(rocket, firing);

            // In space the engine is only heard through the hull: softer and duller.
            float heard = Mathf.Clamp01(air * 3), throttle = (float)rocket.Engine.Throttle;
            engineFilter.cutoffFrequency = Mathf.Lerp(420, 20000, heard * heard);
            Follow(engine, firing ? (.25f + .6f * throttle) * Mathf.Lerp(.45f, 1, heard) : 0, .82f + .22f * throttle, 3);
            float rush = active && alive && rocket.State == ContactState.Flying ? Mathf.Clamp01(Mathf.Sqrt(air) * speed / 450) : 0;
            Follow(wind, rush * .5f, .75f + .7f * rush, 1.5f);
            Follow(reentry, active && alive ? Mathf.Clamp01(reentryIntensity) * .7f : 0, .85f + .3f * Mathf.Clamp01(reentryIntensity), 1.2f);
            Follow(ocean, active && aboveSea ? .4f * Mathf.Clamp01(1 - (float)altitude / 1500) : 0, 1, .5f);
            Follow(thruster, active && steering ? .35f : 0, 1, 9);
        }

        private void PlayEvents(RocketController rocket, bool firing)
        {
            bool flying = rocket.State == ContactState.Flying;
            // A new flight starts without sounds from the previous one.
            if (watched == rocket)
            {
                if (firing && !wasFiring) Play(Sound.EngineIgnition, .8f);
                if (!firing && wasFiring && rocket.State != ContactState.Crashed) Play(Sound.EngineShutdown, .6f);
                if (rocket.ParachuteDeployed && !hadParachute) Play(Sound.ParachuteOpen, .9f);
                if (wasFlying && (rocket.State == ContactState.Landed || rocket.State == ContactState.Grounded)) Play(Sound.Touchdown, Mathf.Clamp((float)rocket.ImpactSpeedMetersPerSecond / 8, .3f, 1));
            }
            watched = rocket; wasFiring = firing; hadParachute = rocket.ParachuteDeployed; wasFlying = flying;
        }

        private static void Follow(AudioSource source, float volume, float pitch, float rate)
        {
            source.volume = Mathf.MoveTowards(source.volume, volume, rate * Time.unscaledDeltaTime);
            source.pitch = Mathf.MoveTowards(source.pitch, pitch, Time.unscaledDeltaTime);
            if (source.volume > 0 && !source.isPlaying && source.clip != null) source.Play();
            else if (source.volume <= 0 && source.isPlaying) source.Stop();
        }
    }
}
