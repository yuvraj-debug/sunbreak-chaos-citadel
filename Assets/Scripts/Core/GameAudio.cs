using System;
using System.Collections.Generic;
using UnityEngine;

namespace RicochetReaper
{
    public enum AnnouncerLine
    {
        Welcome,
        Go,
        BankShot,
        DoubleBank,
        TripleBank,
        ApexRicochet,
        SnapRecall,
        MultiReap,
        PerfectCatch,
        RazorGraze,
        Overdrive,
        WaveClear,
        ChooseBoon,
        BossWarning,
        BossDefeated,
        Unstoppable,
        Shattered,
        ShieldBlocked
    }

    /// <summary>
    /// Centralized audio engine managing Music stems (title/combat/boss),
    /// pooled SFX playback with pitch micro-variance, and non-overlapping Announcer voice lines.
    /// Supports both Mixer-less static gain layer and clean slider binding.
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        public static GameAudio Instance { get; private set; }

        [Header("Music Clips")]
        public AudioClip musicTitle;
        public AudioClip musicCombat;
        public AudioClip musicBoss;

        [Header("SFX Clips")]
        public AudioClip sfxThrow;
        public AudioClip sfxBank1;
        public AudioClip sfxBank2;
        public AudioClip sfxBank3;
        public AudioClip sfxBankMax;
        public AudioClip sfxEnemyHit;
        public AudioClip sfxEnemyKill;
        public AudioClip sfxShieldDeflect;
        public AudioClip sfxRecallHold;
        public AudioClip sfxRecallSnap;
        public AudioClip sfxPerfectCatch;
        public AudioClip sfxCatchNormal;
        public AudioClip sfxDash;
        public AudioClip sfxGraze;
        public AudioClip sfxPlayerHurt;
        public AudioClip sfxVitalPickup;
        public AudioClip sfxWaveClear;
        public AudioClip sfxBossAlarm;
        public AudioClip sfxOverdrive;
        public AudioClip sfxPrismCharge;
        public AudioClip sfxPrismFire;
        public AudioClip sfxBoonSlam;
        public AudioClip sfxUiHover;
        public AudioClip sfxUiClick;
        public AudioClip sfxGameOver;
        public AudioClip sfxVictory;

        [Header("Voice Clips")]
        public AudioClip voWelcome;
        public AudioClip voGo;
        public AudioClip voBankShot;
        public AudioClip voDoubleBank;
        public AudioClip voTripleBank;
        public AudioClip voApexRicochet;
        public AudioClip voSnapRecall;
        public AudioClip voMultiReap;
        public AudioClip voPerfectCatch;
        public AudioClip voRazorGraze;
        public AudioClip voOverdrive;
        public AudioClip voWaveClear;
        public AudioClip voChooseBoon;
        public AudioClip voBossWarning;
        public AudioClip voBossDefeated;
        public AudioClip voUnstoppable;
        public AudioClip voShattered;
        public AudioClip voShieldBlocked;

        [Header("Ambience & Megabonk Chaos SFX")]
        public AudioClip ambWind;
        public AudioClip sfxXpChime;
        public AudioClip sfxGoldCoin;
        public AudioClip sfxChestSpin;
        public AudioClip sfxChestJackpot;
        public AudioClip sfxAirSlam;
        public AudioClip sfxJumpPad;
        public AudioClip sfxChainLightning;
        public AudioClip sfxShrineComplete;
        public AudioClip sfxChaosGong;
        public AudioClip sfxBhopStep;

        AudioSource _musicA;
        AudioSource _musicB;
        AudioSource _ambSource;
        AudioSource _recallLoopSource;
        AudioSource _voiceSource;
        readonly List<AudioSource> _sfxPool = new();
        int _sfxCursor;

        AudioClip _activeMusicClip;
        bool _musicAIsActive = true;
        float _musicCrossfade = 1f;
        float _duckFactor = 1f;
        float _targetDuck = 1f;
        float _lastVoiceTime = -10f;
        int _lastVoicePriority = 0;

        public float MusicGain { get; private set; } = 0.72f;
        public float SfxGain { get; private set; } = 0.90f;
        public float VoiceGain { get; private set; } = 0.95f;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            MusicGain = SaveData.MusicVol;
            SfxGain = SaveData.SfxVol;
            VoiceGain = SaveData.VoiceVol;

            _musicA = CreateSource("Music_A", true, false, 0f);
            _musicB = CreateSource("Music_B", true, false, 0f);
            _ambSource = CreateSource("Amb_Wind", true, false, 0f);
            _recallLoopSource = CreateSource("Recall_Loop", true, false, 0f);
            _voiceSource = CreateSource("Voice_Announcer", false, false, 1f);

            for (int i = 0; i < 16; i++)
                _sfxPool.Add(CreateSource($"SFX_{i}", false, false, 1f));
        }

        void Start()
        {
            if (ambWind != null && _ambSource != null)
            {
                _ambSource.clip = ambWind;
                _ambSource.volume = 0.28f;
                _ambSource.Play();
            }
        }

        AudioSource CreateSource(string label, bool loop, bool playOnAwake, float vol)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = playOnAwake;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.volume = vol;
            return src;
        }

        public void SetMusicVolume(float v)
        {
            MusicGain = Mathf.Clamp01(v);
            SaveData.MusicVol = MusicGain;
            ApplyMusicVolumes();
        }

        public void SetSfxVolume(float v)
        {
            SfxGain = Mathf.Clamp01(v);
            SaveData.SfxVol = SfxGain;
        }

        public void SetVoiceVolume(float v)
        {
            VoiceGain = Mathf.Clamp01(v);
            SaveData.VoiceVol = VoiceGain;
        }

        public void SetMusicDuck(bool ducked)
        {
            _targetDuck = ducked ? 0.36f : 1f;
        }

        public void SetMusicPitch(float pitch)
        {
            float p = Mathf.Clamp(pitch, 0.72f, 1.15f);
            _musicA.pitch = p;
            _musicB.pitch = p;
        }

        public void PlayMusic(AudioClip clip, float fadeSpeed = 2.0f)
        {
            if (clip == null || _activeMusicClip == clip) return;
            _activeMusicClip = clip;
            _musicAIsActive = !_musicAIsActive;

            AudioSource incoming = _musicAIsActive ? _musicA : _musicB;
            incoming.clip = clip;
            incoming.volume = 0f;
            incoming.Play();
            _musicCrossfade = 0f;
        }

        public void PlayTitleMusic()  => PlayMusic(musicTitle);
        public void PlayCombatMusic() => PlayMusic(musicCombat);
        public void PlayBossMusic()   => PlayMusic(musicBoss);

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _musicCrossfade = Mathf.MoveTowards(_musicCrossfade, 1f, dt * 1.4f);
            _duckFactor = Mathf.MoveTowards(_duckFactor, _targetDuck, dt * 3.5f);
            ApplyMusicVolumes();

            if (_recallLoopSource != null && _recallLoopSource.isPlaying)
                _recallLoopSource.volume = Mathf.MoveTowards(_recallLoopSource.volume, SfxGain * 0.52f, dt * 6f);
            if (_ambSource != null)
                _ambSource.volume = 0.28f * SfxGain;
        }

        void ApplyMusicVolumes()
        {
            float baseVol = MusicGain * _duckFactor * 0.38f;
            AudioSource inc = _musicAIsActive ? _musicA : _musicB;
            AudioSource outg = _musicAIsActive ? _musicB : _musicA;
            if (inc != null) inc.volume = baseVol * _musicCrossfade;
            if (outg != null)
            {
                outg.volume = baseVol * (1f - _musicCrossfade);
                if (_musicCrossfade >= 0.999f && outg.isPlaying) outg.Stop();
            }
        }

        public void SetRecallHoldActive(bool active)
        {
            if (_recallLoopSource == null || sfxRecallHold == null) return;
            if (active)
            {
                if (!_recallLoopSource.isPlaying)
                {
                    _recallLoopSource.clip = sfxRecallHold;
                    _recallLoopSource.volume = 0f;
                    _recallLoopSource.Play();
                }
            }
            else if (_recallLoopSource.isPlaying)
            {
                _recallLoopSource.Stop();
            }
        }

        public void PlaySfx(AudioClip clip, float volume = 1f, float pitchMin = 0.95f, float pitchMax = 1.05f)
        {
            if (clip == null || _sfxPool.Count == 0) return;
            var src = _sfxPool[_sfxCursor];
            _sfxCursor = (_sfxCursor + 1) % _sfxPool.Count;
            src.clip = clip;
            src.pitch = UnityEngine.Random.Range(pitchMin, pitchMax);
            src.volume = Mathf.Clamp01(volume * SfxGain);
            src.Play();
        }

        public void PlayBankSound(int bankCount)
        {
            if (bankCount <= 1)      PlaySfx(sfxBank1, 0.85f, 0.97f, 1.04f);
            else if (bankCount == 2) PlaySfx(sfxBank2, 0.95f, 0.98f, 1.04f);
            else if (bankCount == 3) PlaySfx(sfxBank3, 1.00f, 0.99f, 1.05f);
            else                     PlaySfx(sfxBankMax, 1.00f, 0.98f, 1.03f);
        }

        public void PlayKillSound(int chain)
        {
            float p = Mathf.Clamp(0.95f + chain * 0.06f, 0.95f, 1.48f);
            PlaySfx(sfxEnemyKill, 0.95f, p - 0.03f, p + 0.03f);
        }

        public void Announce(AnnouncerLine line, int priority = 1, float minCooldown = 1.15f)
        {
            if (_voiceSource == null) return;
            AudioClip clip = GetVoiceClip(line);
            if (clip == null) return;

            float now = Time.unscaledTime;
            bool playing = _voiceSource.isPlaying;
            if (playing && priority < _lastVoicePriority) return;
            if (now - _lastVoiceTime < minCooldown && priority <= _lastVoicePriority) return;

            _lastVoiceTime = now;
            _lastVoicePriority = priority;
            _voiceSource.clip = clip;
            _voiceSource.volume = VoiceGain * 0.95f;
            _voiceSource.pitch = 1f;
            _voiceSource.Play();
        }

        AudioClip GetVoiceClip(AnnouncerLine line) => line switch
        {
            AnnouncerLine.Welcome       => voWelcome,
            AnnouncerLine.Go            => voGo,
            AnnouncerLine.BankShot      => voBankShot,
            AnnouncerLine.DoubleBank    => voDoubleBank,
            AnnouncerLine.TripleBank    => voTripleBank,
            AnnouncerLine.ApexRicochet  => voApexRicochet,
            AnnouncerLine.SnapRecall    => voSnapRecall,
            AnnouncerLine.MultiReap     => voMultiReap,
            AnnouncerLine.PerfectCatch  => voPerfectCatch,
            AnnouncerLine.RazorGraze    => voRazorGraze,
            AnnouncerLine.Overdrive     => voOverdrive,
            AnnouncerLine.WaveClear     => voWaveClear,
            AnnouncerLine.ChooseBoon    => voChooseBoon,
            AnnouncerLine.BossWarning   => voBossWarning,
            AnnouncerLine.BossDefeated  => voBossDefeated,
            AnnouncerLine.Unstoppable   => voUnstoppable,
            AnnouncerLine.Shattered     => voShattered,
            AnnouncerLine.ShieldBlocked => voShieldBlocked,
            _ => null
        };

        // Convenience API
        public void PlayThrow()        => PlaySfx(sfxThrow, 0.85f, 0.94f, 1.06f);
        public void PlayHit()          => PlaySfx(sfxEnemyHit, 0.80f, 0.92f, 1.08f);
        public void PlayDeflect()      => PlaySfx(sfxShieldDeflect, 0.92f, 0.93f, 1.07f);
        public void PlayRecallSnap()   => PlaySfx(sfxRecallSnap, 0.95f, 0.95f, 1.06f);
        public void PlayPerfectCatch() => PlaySfx(sfxPerfectCatch, 0.96f, 0.99f, 1.03f);
        public void PlayCatchNormal()  => PlaySfx(sfxCatchNormal, 0.65f, 0.94f, 1.06f);
        public void PlayDash()         => PlaySfx(sfxDash, 0.78f, 0.94f, 1.08f);
        public void PlayGraze()        => PlaySfx(sfxGraze, 0.92f, 0.98f, 1.08f);
        public void PlayHurt()         => PlaySfx(sfxPlayerHurt, 0.98f, 0.92f, 1.02f);
        public void PlayPickup()       => PlaySfx(sfxVitalPickup, 0.92f, 0.97f, 1.05f);
        public void PlayWaveClear()    => PlaySfx(sfxWaveClear, 0.96f, 1f, 1f);
        public void PlayBossAlarm()    => PlaySfx(sfxBossAlarm, 1.00f, 1f, 1f);
        public void PlayOverdrive()    => PlaySfx(sfxOverdrive, 0.96f, 1f, 1f);
        public void PlayPrismCharge()  => PlaySfx(sfxPrismCharge, 0.52f, 0.95f, 1.05f);
        public void PlayPrismFire()    => PlaySfx(sfxPrismFire, 0.72f, 0.94f, 1.08f);
        public void PlayBoonSlam()     => PlaySfx(sfxBoonSlam, 0.90f, 0.96f, 1.04f);
        public void PlayUiHover()      => PlaySfx(sfxUiHover, 0.50f, 0.96f, 1.05f);
        public void PlayUiClick()      => PlaySfx(sfxUiClick, 0.75f, 0.97f, 1.03f);
        public void PlayGameOver()     => PlaySfx(sfxGameOver, 0.96f, 1f, 1f);
        public void PlayVictory()      => PlaySfx(sfxVictory, 0.98f, 1f, 1f);

        // Megabonk dopamine & chaos cues!
        public void PlayXpChime(float pitch, bool isGold)
        {
            AudioClip c = isGold && sfxGoldCoin != null ? sfxGoldCoin : (sfxXpChime != null ? sfxXpChime : sfxUiHover);
            PlaySfx(c, isGold ? 0.62f : 0.45f, pitch, pitch);
        }
        public void PlayChestSpin()       => PlaySfx(sfxChestSpin != null ? sfxChestSpin : sfxUiHover, 0.72f, 0.96f, 1.06f);
        public void PlayChestJackpot()    => PlaySfx(sfxChestJackpot != null ? sfxChestJackpot : sfxVictory, 1.0f, 1f, 1f);
        public void PlayAirSlam()         => PlaySfx(sfxAirSlam != null ? sfxAirSlam : sfxEnemyKill, 0.98f, 0.92f, 1.04f);
        public void PlayJumpPad()         => PlaySfx(sfxJumpPad != null ? sfxJumpPad : sfxDash, 0.90f, 0.96f, 1.08f);
        public void PlayChainLightning()  => PlaySfx(sfxChainLightning != null ? sfxChainLightning : sfxBank1, 0.58f, 0.92f, 1.15f);
        public void PlayShrineComplete()  => PlaySfx(sfxShrineComplete != null ? sfxShrineComplete : sfxWaveClear, 0.96f, 1f, 1f);
        public void PlayChaosGong()       => PlaySfx(sfxChaosGong != null ? sfxChaosGong : sfxBossAlarm, 1.0f, 0.94f, 1.0f);
        public void PlayBhopStep(float bhopMult)
        {
            float p = Mathf.Clamp(0.95f + (bhopMult - 1f) * 0.65f, 0.95f, 1.55f);
            PlaySfx(sfxBhopStep != null ? sfxBhopStep : sfxDash, 0.65f, p, p);
        }
    }
}
