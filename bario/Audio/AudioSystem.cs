using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using SDL3;
using Serilog;

namespace bario.Audio {
	public readonly record struct SfxHandle(int Slot, int Generation);

	public sealed class AudioSystem : IDisposable {
		public const string MUSIC_FOLDER = "res/audio/music/";

		const int SFX_VOICES = 32;
		const string TAG_MUSIC = "music";
		const string TAG_SFX = "sfx";

		private IntPtr mixer;
		private readonly Dictionary<string, IntPtr> audioCache = [];

		// Music
		private readonly IntPtr[] musicTracks = new IntPtr[2];
		private int activeMusic = -1;
		private float musicSpeed = 1f;
		private float musicVolume = 1f;

		// SFX
		private readonly IntPtr[] voices = new IntPtr[SFX_VOICES];
		private readonly int[] voiceGeneration = new int[SFX_VOICES];
		private readonly long[] voiceStartedAt = new long[SFX_VOICES];
		private readonly Dictionary<string, long> lastPlayed = [];

		private float musicBusVolume = 1f;
		private float sfxBusVolume = 1f;
		private float masterVolume = 1f;

		public float MasterVolume {
			get => masterVolume;
			set {
				Mixer.SetMixerGain(mixer, Math.Clamp(value, 0f, 1f));
				masterVolume = value;
			}
		}

		public float MusicBusVolume {
			get => musicBusVolume;
			set {
				Mixer.SetTagGain(mixer, TAG_MUSIC, value);
				musicBusVolume = value;
			}
		}

		public float SfxBusVolume {
			get => sfxBusVolume;
			set {
				Mixer.SetTagGain(mixer, TAG_SFX, value);
				sfxBusVolume = value;
			}
		}

		public AudioSystem() {
			Mixer.Init();
			mixer = Mixer.CreateMixerDevice(SDL.AudioDeviceDefaultPlayback, IntPtr.Zero);

			for (int i = 0; i < musicTracks.Length; i++) {
				musicTracks[i] = Mixer.CreateTrack(mixer);
				Mixer.TagTrack(musicTracks[i], TAG_MUSIC);
			}

			for (int i = 0; i < SFX_VOICES; i++) {
				voices[i] = Mixer.CreateTrack(mixer);
				Mixer.TagTrack(voices[i], TAG_SFX);
			}
		}

		public void LoadAudio(string name, string path) {
			if (audioCache.ContainsKey(name)) { return; }
			audioCache[name] = Mixer.LoadAudio(mixer, path, true);
		}

		public bool IsAudioPresent(string name) {
			return audioCache.ContainsKey(name);
		}

		public void PlayMusic(string name, float volume = 1f, float speed = 1f, float fadeSeconds = 0.5f, bool loop = true) {
			if (!audioCache.TryGetValue(name, out IntPtr audio)) {
				Log.Warning("Audio clip " + name + " was not present");
				return;
			}

			if (activeMusic >= 0) {
				Mixer.StopTrack(musicTracks[activeMusic], SecondsToFrames(musicTracks[activeMusic], fadeSeconds));
			}

			activeMusic = (activeMusic + 1) % musicTracks.Length;
			IntPtr track = musicTracks[activeMusic];
			musicVolume = volume;
			musicSpeed = speed;

			Mixer.SetTrackAudio(track, audio);
			Mixer.SetTrackGain(track, volume);
			Mixer.SetTrackFrequencyRatio(track, speed);
			Mixer.PlayTrack(track, PlayOptions(loop ? -1 : 0, fadeSeconds));
		}

		public void StopMusic(float fadeSeconds = 0.5f) {
			if (activeMusic < 0) { return; }
			Mixer.StopTrack(
				musicTracks[activeMusic],
				SecondsToFrames(musicTracks[activeMusic], fadeSeconds)
			);
		}

		public void PauseMusic() {
			if (activeMusic >= 0) {
				Mixer.PauseTrack(musicTracks[activeMusic]);
			}
		}

		public void ResumeMusic() {
			if (activeMusic >= 0) {
				Mixer.ResumeTrack(musicTracks[activeMusic]);
			}
		}

		public void SetMusicVolume(float volume) {
			musicVolume = Math.Clamp(volume, 0f, 1f);
			if (activeMusic >= 0) {
				Mixer.SetTrackGain(musicTracks[activeMusic], musicVolume);
			}
		}

		public void SetMusicSpeed(float speed) {
			musicSpeed = Math.Clamp(speed, 0.01f, 10f);
			if (activeMusic >= 0) {
				Mixer.SetTrackFrequencyRatio(musicTracks[activeMusic], speed);
			}
		}

		public SfxHandle? PlaySfx(string name, float volume = 1f, float speed = 1f, float pitchJitter = 0f, float minIntervalSeconds = 0f, bool loop = false) {
			if (!audioCache.TryGetValue(name, out IntPtr audio)) { return null; }

			long now = Environment.TickCount64;

			if (minIntervalSeconds > 0f && lastPlayed.TryGetValue(name, out long last)
				&& now - last < minIntervalSeconds * 1000f) { return null; }
			lastPlayed[name] = now;

			int slot = FindFreeVoice();
			if (slot < 0) {
				slot = FindOldestVoice();
			}

			if (pitchJitter > 0f) {
				speed *= 1f + (Random.Shared.NextSingle() * 2f - 1f) * pitchJitter;
			}

			IntPtr track = voices[slot];
			voiceGeneration[slot]++;
			voiceStartedAt[slot] = now;

			Mixer.StopTrack(track, 0);
			Mixer.SetTrackAudio(track, audio);
			Mixer.SetTrackGain(track, volume);
			Mixer.SetTrackFrequencyRatio(track, speed);
			Mixer.PlayTrack(track, PlayOptions(loop ? -1 : 0, 0f));

			return new SfxHandle(slot, voiceGeneration[slot]);
		}

		public bool IsPlaying(SfxHandle h) {
			return IsValid(h) && Mixer.TrackPlaying(voices[h.Slot]);
		}

		public void SetSfxVolume(SfxHandle h, float volume) {
			if (!IsValid(h)) { return; }
			Mixer.SetTrackGain(voices[h.Slot], Math.Clamp(volume, 0f, 1f));
		}

		public void SetSfxSpeed(SfxHandle h, float speed) {
			if (!IsValid(h)) { return; }
			Mixer.SetTrackFrequencyRatio(voices[h.Slot], Math.Clamp(speed, 0.01f, 10f));
		}

		public void StopSfx(SfxHandle h, float fadeSeconds = 0f) {
			if (!IsValid(h)) { return; }
			Mixer.StopTrack(voices[h.Slot], SecondsToFrames(voices[h.Slot], fadeSeconds));
		}

		public void PauseAllSfx() {
			Mixer.PauseTag(mixer, TAG_SFX);
		}

		public void ResumeAllSfx() {
			Mixer.ResumeTag(mixer, TAG_SFX);
		}

		public void StopAllSfx() {
			Mixer.StopTag(mixer, TAG_SFX, 0);
		}

		private bool IsValid(SfxHandle h) {
			return h.Slot >= 0 && h.Slot < SFX_VOICES && voiceGeneration[h.Slot] == h.Generation;
		}

		private int FindFreeVoice() {
			for (int i = 0; i < SFX_VOICES; i++) {
				if (!Mixer.TrackPlaying(voices[i]) && !Mixer.TrackPaused(voices[i])) {
					return i;
				}
			}

			return -1;
		}

		private int FindOldestVoice() {
			int oldest = 0;

			for (int i = 1; i < SFX_VOICES; i++) {
				if (voiceStartedAt[i] < voiceStartedAt[oldest]) {
					oldest = i;
				}
			}

			return oldest;
		}

		private static long SecondsToFrames(IntPtr track, float seconds) {
			return Mixer.TrackMSToFrames(track, (long)(seconds * 1000f));
		}

		private static uint? optionsToDispose = null;

		private static uint PlayOptions(int loops, float fadeInSeconds) {
			if (optionsToDispose.HasValue) {
				SDL.DestroyProperties(optionsToDispose.Value);
			}
			
			uint options = SDL.CreateProperties();
			optionsToDispose = options;

			SDL.SetNumberProperty(options, Mixer.Props.PlayLoopsNumber, loops);
			SDL.SetNumberProperty(options, Mixer.Props.PlayFadeInMillisecondsNumber, (long)(fadeInSeconds * 1000));

			return options;
		}

		public void Dispose() {
			if (optionsToDispose.HasValue) {
				SDL.DestroyProperties(optionsToDispose.Value);
			}

			foreach (IntPtr audio in audioCache.Values) {
				Mixer.DestroyAudio(audio);
			}

			audioCache.Clear();

			Mixer.DestroyMixer(mixer);
			Mixer.Quit();
		}
	}
}
