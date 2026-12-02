using System.Collections;
using UnityEngine;
using UnityEngine.Audio;

public sealed class MainMenuAudioController : MonoBehaviour
{
    private const string BGMGroupPath = "Master/BGM";
    private AudioSource musicSource;
    private AudioClip[] musicPlaylist;
    private bool initialized;

    public void Initialize(
        AudioMixer mixer,
        AudioClip firstTrack,
        AudioClip secondTrack)
    {
        if (initialized)
            return;

        initialized = true;
        musicPlaylist = new[] { firstTrack, secondTrack };
        AudioMixerGroup bgmGroup = FindGroup(mixer, BGMGroupPath);
        musicSource = CreateSource(bgmGroup);

        if (firstTrack == null || secondTrack == null)
        {
            Debug.LogError("MainMenuAudioController: Both menu music clips must be assigned.", this);
            return;
        }

        StartCoroutine(PlayMusicPlaylist());
    }

    private IEnumerator PlayMusicPlaylist()
    {
        int trackIndex = 0;
        while (true)
        {
            AudioClip track = musicPlaylist[trackIndex];
            musicSource.clip = track;
            musicSource.Play();

            // Wait for the current song to finish before advancing to the next track.
            while (musicSource.isPlaying)
                yield return null;

            trackIndex = (trackIndex + 1) % musicPlaylist.Length;
        }
    }

    private AudioSource CreateSource(AudioMixerGroup outputGroup)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.outputAudioMixerGroup = outputGroup;
        return source;
    }

    private static AudioMixerGroup FindGroup(AudioMixer mixer, string groupPath)
    {
        if (mixer == null)
            return null;

        AudioMixerGroup[] groups = mixer.FindMatchingGroups(groupPath);
        if (groups.Length == 0)
        {
            Debug.LogError($"MainMenuAudioController: Mixer group '{groupPath}' was not found.");
            return null;
        }

        return groups[0];
    }

}
