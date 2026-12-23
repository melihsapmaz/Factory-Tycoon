using System;
using FactoryTycoon.Audio;
using NUnit.Framework;
using UnityEngine;

namespace FactoryTycoon.Tests.EditMode
{
    public sealed class AudioSystemTests
    {
        [Test]
        public void AudioSettings_ClampsVolumes_AndRespectsMute()
        {
            var settings = new FactoryAudioSettings();
            settings.SetMaster(1.5f, save: false);
            settings.SetMusic(0.5f, save: false);
            settings.SetSfx(-0.4f, save: false);
            settings.SetAmbient(0.8f, save: false);

            Assert.AreEqual(1.0f, settings.MasterVolume, 0.001f);
            Assert.AreEqual(0.5f, settings.MusicVolume, 0.001f);
            Assert.AreEqual(0.0f, settings.SfxVolume, 0.001f);
            Assert.AreEqual(0.8f, settings.AmbientVolume, 0.001f);
            Assert.AreEqual(0.5f, settings.EffectiveMusicVolume, 0.001f);
            Assert.AreEqual(0.8f, settings.EffectiveAmbientVolume, 0.001f);

            settings.SetMuted(true, save: false);
            Assert.AreEqual(0f, settings.EffectiveMusicVolume, 0.001f);
            Assert.AreEqual(0f, settings.EffectiveSfxVolume, 0.001f);
            Assert.AreEqual(0f, settings.EffectiveAmbientVolume, 0.001f);
        }

        [Test]
        public void ProceduralAudioBank_GeneratesValidNonSilentClips_ForAllSoundEffectsAndLoops()
        {
            foreach (SoundEffectId id in Enum.GetValues(typeof(SoundEffectId)))
            {
                var clip = ProceduralAudioBank.CreateSfxClip(id);
                Assert.IsNotNull(clip, $"Null clip for {id}");
                Assert.Greater(clip.samples, 1000, $"Too short clip for {id}");

                float[] buf = new float[clip.samples];
                clip.GetData(buf, 0);
                float peak = 0f;
                for (int i = 0; i < buf.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(buf[i]));
                Assert.Greater(peak, 0.05f, $"Clip {id} is silent");
                Assert.LessOrEqual(peak, 1.0f, $"Clip {id} clips above 1.0");
                UnityEngine.Object.DestroyImmediate(clip);
            }

            var music = ProceduralAudioBank.CreateAmbientMusicLoop();
            var hum = ProceduralAudioBank.CreateFactoryHumLoop();
            Assert.IsNotNull(music);
            Assert.IsNotNull(hum);
            Assert.Greater(music.samples, ProceduralAudioBank.SampleRate * 10);
            Assert.Greater(hum.samples, ProceduralAudioBank.SampleRate * 2);
            UnityEngine.Object.DestroyImmediate(music);
            UnityEngine.Object.DestroyImmediate(hum);
        }
    }
}
