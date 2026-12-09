using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using System.Collections;

public class BackgroundMusicPlayer : Singleton<BackgroundMusicPlayer>
{
    private MusicFader _musicFader;
    private AudioSource _audioSource;

    private BackgroundMusicPlayer()
    {
        GameObject obj = new GameObject("BGM Player");
        _audioSource = obj.AddComponent<AudioSource>();
        _audioSource.loop = true;
        _audioSource.clip = SelectedClip;

        _musicFader = new MusicFader(_audioSource);
    }

    public float Volume
    {
        set { _audioSource.volume = value; }
    }

    public void Play()
    {
        _musicFader.FadeIn(SfxManager.MusicAudioVolume);
    }

    public void Stop()
    {
        _musicFader.FadeOut();
    }

    // The menu music picked in the options (Audio tab): UberStrike 4.3 or Steam. Falls back to the 4.3 track.
    private static AudioClip SelectedClip
    {
        get
        {
            AudioClip clip = null;
            if (ApplicationDataManager.Exists && ApplicationDataManager.ApplicationOptions.AudioSteamMenuMusic)
                clip = SfxManager.GetAudioClip(SoundEffectType.BGMSteamHome);
            return clip != null ? clip : SfxManager.GetAudioClip(SoundEffectType.BGMSeletronRadio);
        }
    }

    // Switches to the picked track; if music is playing it goes on with the new track.
    public void UpdateTrack()
    {
        AudioClip clip = SelectedClip;
        if (clip == null || clip == _audioSource.clip) return;
        bool playing = _audioSource.isPlaying;
        _audioSource.Stop();
        _audioSource.clip = clip;
        if (playing) _audioSource.Play();
    }
}